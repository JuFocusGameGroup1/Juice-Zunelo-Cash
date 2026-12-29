using System;
using System.Collections.Generic;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// Opens, stacks and queues the popups. It sits on the Popups node, the last child of the design
    /// root in GameBoot.prefab, so whatever it instantiates there covers the HUD and the withdraw
    /// screen. Only the top of the stack is visible: a popup opened with <see cref="Push{T}()"/>
    /// hides the one below and brings it back when it closes, while one opened with
    /// <see cref="Replace{T}()"/> closes the one below instead. <see cref="Changed"/> fires once the
    /// stack and the queue have settled — GameUI pauses the board on it.
    /// </summary>
    public sealed class PopupManager : MonoBehaviour
    {
        [SerializeField] private FailPopup _failPopup;
        [SerializeField] private RestartPopup _restartPopup;
        [SerializeField] private SettingsPopup _settingsPopup;
        [SerializeField] private RewardPopup _levelUpPopup;
        [SerializeField] private RewardPopup _luckyBonusPopup;
        [SerializeField] private TutorialPopup _tutorialPopup;
        [SerializeField] private LevelStartHintPopup _levelStartHintPopup;
        [SerializeField] private AdOfferPopup _adOfferPopup;
        [SerializeField] private InfoPopup _infoPopup;
        [SerializeField] private NoNetworkPopup _noNetworkPopup;

        private readonly List<PopupView> _stack = new List<PopupView>();
        private readonly Queue<Action> _queue = new Queue<Action>();
        private Dictionary<Type, PopupView> _prefabs;
        private int _settling;
        private int _version;

        public event Action Changed;

        /// <summary>True while a popup is on the stack; one that is closing no longer counts.</summary>
        public bool AnyOpen => _stack.Count > 0;

        /// <summary>Popups on the stack, hidden ones included.</summary>
        public int Count => _stack.Count;

        public PopupView Top => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;

        /// <summary>
        /// The two layouts that share <see cref="RewardPopup"/>: <see cref="Replace{T}()"/> cannot
        /// tell them apart, so the lucky bonus goes through the overloads that take a prefab.
        /// </summary>
        public RewardPopup LevelUpPrefab => _levelUpPopup;

        public RewardPopup LuckyBonusPrefab => _luckyBonusPopup;

        // ---- Opening ----------------------------------------------------------------------

        /// <summary>Closes what is open, then opens the prefab of <typeparamref name="T"/>.</summary>
        public T Replace<T>() where T : PopupView
        {
            return Open(PrefabOf(typeof(T)), false) as T;
        }

        /// <summary>Opens the prefab of <typeparamref name="T"/> above what is open and hides the one below.</summary>
        public T Push<T>() where T : PopupView
        {
            return Open(PrefabOf(typeof(T)), true) as T;
        }

        /// <summary>As <see cref="Replace{T}()"/>, for a view class with more than one prefab.</summary>
        public T Replace<T>(T prefab) where T : PopupView
        {
            return Open(prefab, false) as T;
        }

        /// <summary>As <see cref="Push{T}()"/>, for a view class with more than one prefab.</summary>
        public T Push<T>(T prefab) where T : PopupView
        {
            return Open(prefab, true) as T;
        }

        /// <summary>Runs <paramref name="show"/> once nothing is open; a popup it opens holds the rest back.</summary>
        public void Enqueue(Action show)
        {
            _queue.Enqueue(show);
            ShowNext();
        }

        /// <summary>Opens what the queue holds, as long as nothing is on the stack.</summary>
        public void ShowNext()
        {
            Settle(Drain);
        }

        // ---- Closing ----------------------------------------------------------------------

        public void CloseTop()
        {
            PopupView top = Top;
            if (top != null)
            {
                top.Close();
            }
        }

        /// <summary>Opens the no-network popup (画板 没有网络) with prefab default copy unless overridden.</summary>
        public NoNetworkPopup ShowNoNetwork(Action onRetry = null, Action onClose = null)
        {
            NoNetworkPopup popup = Replace<NoNetworkPopup>();
            if (popup != null)
            {
                popup.Bind(onRetry, onClose);
            }
            return popup;
        }

        /// <summary>The back key: closes the top popup unless it insists on a choice.</summary>
        /// <returns>True when something was closed.</returns>
        public bool DismissTop()
        {
            PopupView top = Top;
            if (top == null || !top.CloseOnBackdrop)
            {
                return false;
            }

            top.Close();
            return true;
        }

        /// <summary>Closes every popup, hidden or not. What is queued stays queued.</summary>
        public void CloseAll()
        {
            Settle(delegate
            {
                for (int i = _stack.Count - 1; i >= 0; i--)
                {
                    _stack[i].Close();
                }
            });
        }

        public void ClearQueue()
        {
            _queue.Clear();
        }

        internal void Forget(PopupView popup)
        {
            bool wasTop = Top == popup;
            if (!_stack.Remove(popup))
            {
                return;
            }

            _version++;

            if (_settling > 0)
            {
                // The step in progress (a Replace, a CloseAll) decides what comes next.
                return;
            }

            // The popup is already off the stack, so the step below looks like "nothing changed".
            Settle(delegate
            {
                if (Top != null)
                {
                    if (wasTop)
                    {
                        Top.Reshow();
                    }
                }
                else
                {
                    Drain();
                }
            }, true);
        }

        // ---- Internals ---------------------------------------------------------------------

        private PopupView Open(PopupView prefab, bool onTop)
        {
            if (prefab == null)
            {
                Debug.LogError("[Juice Zunelo Cash] " + name + ": no popup prefab to open" + (onTop ? " on top" : string.Empty) + " — a field of PopupManager is not assigned.");
                return null;
            }

            PopupView view = null;
            Settle(delegate
            {
                if (Top != null)
                {
                    if (onTop)
                    {
                        Top.Hide();
                    }
                    else
                    {
                        Top.Close();
                    }
                }

                view = Instantiate(prefab, transform, false);
                view.Show(this);
                _stack.Add(view);
                _version++;
            });
            return view;
        }

        private void Drain()
        {
            while (_queue.Count > 0 && _stack.Count == 0)
            {
                _queue.Dequeue()();
            }
        }

        /// <summary>
        /// Runs a step that opens or closes popups without the stack reacting halfway: a popup that
        /// closes inside it is only taken off the stack, and the queue and the popup underneath wait
        /// for the end of the step. Raises <see cref="Changed"/> once that is over, unless the step
        /// changed nothing (<paramref name="changed"/> tells when the caller already did) — so a
        /// queue that only waits stays silent.
        /// </summary>
        private void Settle(Action step, bool changed = false)
        {
            int version = _version;
            _settling++;
            try
            {
                step();
            }
            finally
            {
                _settling--;
            }

            if (_settling == 0 && (changed || _version != version))
            {
                Changed?.Invoke();
            }
        }

        private PopupView PrefabOf(Type type)
        {
            if (_prefabs == null)
            {
                _prefabs = new Dictionary<Type, PopupView>
                {
                    { typeof(FailPopup), _failPopup },
                    { typeof(RestartPopup), _restartPopup },
                    { typeof(SettingsPopup), _settingsPopup },
                    { typeof(RewardPopup), _levelUpPopup },
                    { typeof(TutorialPopup), _tutorialPopup },
                    { typeof(LevelStartHintPopup), _levelStartHintPopup },
                    { typeof(AdOfferPopup), _adOfferPopup },
                    { typeof(InfoPopup), _infoPopup },
                    { typeof(NoNetworkPopup), _noNetworkPopup },
                };
            }

            _prefabs.TryGetValue(type, out PopupView prefab);
            return prefab;
        }
    }
}
