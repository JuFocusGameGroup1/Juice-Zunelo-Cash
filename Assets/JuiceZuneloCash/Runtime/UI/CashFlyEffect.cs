using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Withdraw;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// Cash 收集动画：1:1 移植 Casual（解环）FlyMoneyBar + HeadBar.ShowAddMoneyAnim 的做法。
    /// - Play：10 张钞票同时出发，各沿 _moneyList 的一组两点路径散开（时长 0.25+0.025*i），
    ///   再按 InCubic 直线飞 0.55s 到顶部金额图标（DOMove 世界坐标）；整组结束后统一回调。
    /// - 飞行途中顶部余额保持不变，整组到达后才刷新余额并弹 "+$金额"（停 0.55s，再用 0.45s 上移 18px 并淡出）。
    /// - 弹窗领奖的飞钱等领奖弹窗关闭后再起飞（对应 Casual 的 pendingPopupFlight / IsClaimPopupVisible），
    ///   飞行期间锁定余额文本避免 HUD 快照覆盖，且外部在 IsBusy 时暂缓下一个奖励弹窗（对应 Casual 的 shownReward 门控）。
    /// JZC 未引入 DOTween，两段补间用 LateUpdate 手动按相同曲线求值，图标走简单对象池。
    /// </summary>
    public sealed class CashFlyEffect : MonoBehaviour
    {
        // Casual 参考分辨率 1080x1920，JZC 设计宽度 540，偏移与图标尺寸按 0.5 等比缩放。
        private const float ScaleRatio = 0.5f;

        /// <summary>每张钞票代表的金额面额；张数 = ceil(amount / AmountPerNote)，夹在 [1, MaxNoteCount]。</summary>
        public const double DefaultAmountPerNote = 2d;
        public const int MaxNoteCount = 10;

        /// <summary>运行时使用的单张面额，默认 $2 一张。</summary>
        public double AmountPerNote = DefaultAmountPerNote;

        private const float BaseTime = 0.25f;
        private const float MoneyFlyTime = 0.55f;
        private const int CashRingIconCount = 3;
        private const float CashRingIconDelay = 0.12f;

        private const float AddLabelHoldSeconds = 0.55f;
        private const float AddLabelFadeSeconds = 0.45f;
        private const float AddLabelRisePixels = 18f;

        // Casual FlyMoneyBar._moneyList 原表（播放时乘以 ScaleRatio）
        private static readonly Vector2[][] MoneyListRaw =
        {
            new[] { new Vector2(-70f, 0f), new Vector2(-70f, -80f) },
            new[] { new Vector2(70f, 0f), new Vector2(70f, -80f) },
            new[] { new Vector2(-100f, 0f), new Vector2(-100f, -80f) },
            new[] { new Vector2(100f, 0f), new Vector2(100f, -80f) },
            new[] { new Vector2(-130f, 35f), new Vector2(-130f, -50f) },
            new[] { new Vector2(130f, 75f), new Vector2(130f, -10f) },
            new[] { new Vector2(-150f, 0f), new Vector2(-150f, -80f) },
            new[] { new Vector2(166f, 0f), new Vector2(166f, -80f) },
            new[] { new Vector2(-178f, 133f), new Vector2(-178f, 30f) },
            new[] { new Vector2(145f, 0f), new Vector2(145f, -80f) },
        };

        private enum FlightMode
        {
            Group = 0,
            Single = 1,
            CashRing = 2
        }

        private sealed class NoteItem
        {
            public RectTransform Rect;
            public Vector2 PathStartLocal;
            public Vector2 PathEndLocal;
            public float AnimSeconds;
            public float Delay;
            public bool Phase2Started;
            public Vector3 Phase2StartWorld;
            public Vector3 Phase2EndWorld;
            public bool Arrived;
        }

        private sealed class Flight
        {
            public double Amount;
            public float StartTime;
            public Action OnComplete;
            public readonly List<NoteItem> Notes = new List<NoteItem>();
        }

        private struct PendingPopupFly
        {
            public double Amount;
            public Vector2 OriginLocal;
        }

        private readonly List<Flight> _flights = new List<Flight>();
        private readonly List<PendingPopupFly> _pendingPopup = new List<PendingPopupFly>();
        private readonly Stack<RectTransform> _pool = new Stack<RectTransform>();

        private Sprite _cashSprite;
        private Func<double> _getBalance;
        private Func<bool> _canPlaySound;
        private GameScreen _screen;
        private RectTransform _targetIcon;
        private Text _cashLabel;
        private Canvas _rootCanvas;

        private Text _addLabel;
        private Vector2 _addOrigin;
        private Color _addBaseColor = Color.white;
        private float _addStartTime;
        private double _frameGain;
        private int _gainFrame = -1;
        private bool _addPlaying;

        private AudioSource _audio;
        private AudioClip _flyClip;

        /// <summary>外部提供：是否还有领奖弹窗开着（开着时不开始弹窗飞钱，对齐 Casual IsClaimPopupVisible）。</summary>
        public Func<bool> PopupBlocked;

        public int ActiveFlightCount => _flights.Count;
        public bool IsBusy => _flights.Count > 0 || _pendingPopup.Count > 0;

        public static CashFlyEffect Attach(RectTransform parent, GameScreen screen, Func<double> getBalance, Func<bool> canPlaySound = null)
        {
            var go = new GameObject("CashFlyLayer", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = parent.pivot;
            rt.anchoredPosition = Vector2.zero;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.SetAsLastSibling();

            var effect = go.AddComponent<CashFlyEffect>();
            effect.Configure(screen, getBalance, canPlaySound);
            return effect;
        }

        private void Configure(GameScreen screen, Func<double> getBalance, Func<bool> canPlaySound)
        {
            _screen = screen;
            _getBalance = getBalance;
            _canPlaySound = canPlaySound;
            _rootCanvas = GetComponentInParent<Canvas>();
            if (_rootCanvas != null) _rootCanvas = _rootCanvas.rootCanvas;

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _flyClip = Resources.Load<AudioClip>("FlyMoney");

            _cashSprite = Resources.Load<Sprite>("FlyCashUs");
            if (screen == null)
            {
                return;
            }

            _cashLabel = screen.CashLabel;
            _targetIcon = screen.CashTarget;
            if (_cashSprite == null && _targetIcon != null)
            {
                _cashSprite = _targetIcon.GetComponent<Image>()?.sprite;
            }

            if (_cashLabel != null)
            {
                _addBaseColor = new Color(0.22f, 0.78f, 0.2f, 1f);
            }
        }

        private Camera UiCamera => _rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? _rootCanvas.worldCamera
            : null;

        /// <summary>startLocal 为父节点（DesignRoot）本地坐标。fromPopup=true 时等领奖弹窗关闭后起飞 10 张。</summary>
        public void Play(double amount, Vector2 startLocal, bool fromPopup)
        {
            if (amount <= 0d || _cashLabel == null || _cashSprite == null || _targetIcon == null)
            {
                return;
            }

            transform.SetAsLastSibling();
            if (fromPopup)
            {
                _pendingPopup.Add(new PendingPopupFly { Amount = amount, OriginLocal = startLocal });
                LockAndFreezeBalanceText();
                TryStartPendingPopups();
                return;
            }

            PlayFlight(startLocal, amount, FlightMode.Group, null);
        }

        /// <summary>Casual FlyMoneyBar.Play：10 张整组从指定屏幕位置飞向顶部。</summary>
        public void PlayAtScreen(Vector2 screenPosition, double amount, Action onComplete = null)
        {
            Vector2 local = ScreenToLocalScreen(screenPosition);
            PlayFlightLocal(local, amount, FlightMode.Group, onComplete);
        }

        /// <summary>Casual FlyMoneyBar.PlaySingle：1 张先上跳再飞向顶部。</summary>
        public void PlaySingleAtScreen(Vector2 screenPosition, double amount, Action onComplete = null)
        {
            Vector2 local = ScreenToLocalScreen(screenPosition);
            PlayFlightLocal(local, amount, FlightMode.Single, onComplete);
        }

        /// <summary>Casual FlyMoneyBar.PlayCashRing：3 张依次发射、整组到达只回调一次。</summary>
        public void PlayCashRingAtScreen(Vector2 screenPosition, double amount, Action onComplete = null)
        {
            Vector2 local = ScreenToLocalScreen(screenPosition);
            PlayFlightLocal(local, amount, FlightMode.CashRing, onComplete);
        }

        private void TryStartPendingPopups()
        {
            if (_pendingPopup.Count == 0)
            {
                return;
            }
            if (PopupBlocked != null && PopupBlocked())
            {
                return;
            }

            while (_pendingPopup.Count > 0)
            {
                if (PopupBlocked != null && PopupBlocked())
                {
                    return;
                }
                PendingPopupFly item = _pendingPopup[0];
                _pendingPopup.RemoveAt(0);
                PlayFlight(item.OriginLocal, item.Amount, FlightMode.Group, null);
            }
        }

        private void PlayFlight(Vector2 startLocalInParent, double amount, FlightMode mode, Action onComplete)
        {
            RectTransform layerRt = (RectTransform)transform;
            Vector2 startInLayer = layerRt.parent != null
                ? (Vector2)layerRt.InverseTransformPoint(layerRt.parent.TransformPoint(new Vector3(startLocalInParent.x, startLocalInParent.y, 0f)))
                : startLocalInParent;
            PlayFlightLocal(startInLayer, amount, mode, onComplete);
        }

        private void PlayFlightLocal(Vector2 startInLayer, double amount, FlightMode mode, Action onComplete)
        {
            transform.SetAsLastSibling();
            var flight = new Flight
            {
                Amount = amount,
                StartTime = Time.unscaledTime,
                OnComplete = onComplete
            };

            int count = mode == FlightMode.Group
                ? GetNoteCountForAmount(amount, AmountPerNote)
                : mode == FlightMode.CashRing ? CashRingIconCount : 1;
            for (int i = 0; i < count; i++)
            {
                float animTime = mode == FlightMode.Single ? 0.12f : BaseTime + 0.025f * i;
                Vector2 localA = startInLayer;
                Vector2 localB = startInLayer;
                if (mode == FlightMode.Single)
                {
                    localA += new Vector2(0f, 24f * ScaleRatio);
                    localB += new Vector2(0f, 16f * ScaleRatio);
                }
                else
                {
                    localA += MoneyListRaw[i][0] * ScaleRatio;
                    localB += MoneyListRaw[i][1] * ScaleRatio;
                }

                RectTransform icon = RentIcon();
                icon.localPosition = new Vector3(startInLayer.x, startInLayer.y, 0f);
                icon.localScale = Vector3.one;
                icon.gameObject.SetActive(true);

                flight.Notes.Add(new NoteItem
                {
                    Rect = icon,
                    PathStartLocal = localA,
                    PathEndLocal = localB,
                    AnimSeconds = animTime,
                    Delay = mode == FlightMode.CashRing ? CashRingIconDelay * i : 0f
                });
            }

            _flights.Add(flight);
            LockAndFreezeBalanceText();

            if (Application.isPlaying && _flyClip != null && _audio != null &&
                (_canPlaySound == null || _canPlaySound()))
            {
                _audio.PlayOneShot(_flyClip, 0.8f);
            }
        }

        /// <summary>按金额算纸币张数：向上取整，最少 1 张、最多 MaxNoteCount(10) 张。小于等于 0 的金额返回 0。</summary>
        public static int GetNoteCountForAmount(double amount, double amountPerNote = DefaultAmountPerNote)
        {
            if (amount <= 0d || amountPerNote <= 0d)
            {
                return 0;
            }

            // 减去极小容差避免 20/10 = 2.0000000000000004 被向上取整成 3
            double raw = Math.Ceiling(amount / amountPerNote - 1e-9);
            if (raw < 1d) raw = 1d;
            if (raw > MaxNoteCount) raw = MaxNoteCount;
            return (int)raw;
        }

        private Vector2 ScreenToLocalScreen(Vector2 screenPosition)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screenPosition, UiCamera, out Vector2 local))
            {
                return local;
            }
            return Vector2.zero;
        }

        private RectTransform RentIcon()
        {
            while (_pool.Count > 0)
            {
                RectTransform pooled = _pool.Pop();
                if (pooled == null) continue;
                if (pooled.parent != transform) pooled.SetParent(transform, false);
                Image pooledImg = pooled.GetComponent<Image>();
                if (pooledImg != null) pooledImg.sprite = _cashSprite;
                pooled.localScale = Vector3.one;
                return pooled;
            }

            var go = new GameObject("MoneyPrefab", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(transform, false);
            rt.localScale = Vector3.one;
            Image img = go.GetComponent<Image>();
            img.sprite = _cashSprite;
            img.raycastTarget = false;
            img.preserveAspect = false;
            rt.sizeDelta = new Vector2(106.89f, 98.559f) * ScaleRatio;
            return rt;
        }

        private void ReturnIcon(RectTransform icon)
        {
            if (icon == null) return;
            icon.gameObject.SetActive(false);
            if (icon.parent != transform) icon.SetParent(transform, false);
            _pool.Push(icon);
        }

        private double ComputeUndelivered()
        {
            double sum = 0d;
            for (int i = 0; i < _flights.Count; i++) sum += _flights[i].Amount;
            for (int i = 0; i < _pendingPopup.Count; i++) sum += _pendingPopup[i].Amount;
            return sum;
        }

        private void LockAndFreezeBalanceText()
        {
            if (_screen != null) _screen.CashLabelLocked = true;
            UpdateMoneyText();
        }

        private void UpdateMoneyText()
        {
            if (_cashLabel != null && _getBalance != null)
            {
                _cashLabel.text = WithdrawCopy.FormatCash(Math.Max(0d, _getBalance() - ComputeUndelivered()));
            }
        }

        private void LateUpdate()
        {
            TryStartPendingPopups();
            TickFlights(Time.unscaledTime);
            TickAddLabel(Time.unscaledTime);
        }

        private void TickFlights(float now)
        {
            for (int f = _flights.Count - 1; f >= 0; f--)
            {
                Flight flight = _flights[f];
                float flightTime = now - flight.StartTime;
                int arrivedCount = 0;

                for (int i = 0; i < flight.Notes.Count; i++)
                {
                    NoteItem note = flight.Notes[i];
                    if (note.Arrived)
                    {
                        arrivedCount++;
                        continue;
                    }

                    float localTime = flightTime - note.Delay;
                    if (localTime < note.AnimSeconds)
                    {
                        // 第一段：DOLocalPath 两点路径（DOTween 默认 Ease.OutQuad）
                        float t = Mathf.Clamp01(localTime / Mathf.Max(0.0001f, note.AnimSeconds));
                        float eased = 1f - (1f - t) * (1f - t);
                        Vector2 p = Vector2.LerpUnclamped(note.PathStartLocal, note.PathEndLocal, eased);
                        note.Rect.localPosition = new Vector3(p.x, p.y, 0f);
                        note.Rect.localRotation = Quaternion.identity;
                    }
                    else
                    {
                        if (!note.Phase2Started)
                        {
                            note.Phase2Started = true;
                            note.Phase2StartWorld = note.Rect.position;
                            note.Phase2EndWorld = _targetIcon.position;
                        }

                        // 第二段：DOMove(target.position, 0.55s).SetEase(InCubic)
                        float u = Mathf.Clamp01((localTime - note.AnimSeconds) / MoneyFlyTime);
                        float easeInCubic = u * u * u;
                        note.Rect.position = Vector3.LerpUnclamped(note.Phase2StartWorld, note.Phase2EndWorld, easeInCubic);
                    }

                    if (localTime >= note.AnimSeconds + MoneyFlyTime)
                    {
                        note.Arrived = true;
                        arrivedCount++;
                        ReturnIcon(note.Rect);
                    }
                }

                if (arrivedCount >= flight.Notes.Count)
                {
                    _flights.RemoveAt(f);
                    Action onComplete = flight.OnComplete;
                    // Casual：到达后才入账刷新金额并弹 ShowAddMoneyAnim
                    UpdateMoneyText();
                    if (flight.Amount > 0d)
                    {
                        ShowAddMoneyAnim(flight.Amount);
                    }
                    onComplete?.Invoke();
                }
            }

            if (!IsBusy)
            {
                if (_screen != null && _screen.CashLabelLocked)
                {
                    _screen.CashLabelLocked = false;
                }
                UpdateMoneyText();
            }
        }

        private void ShowAddMoneyAnim(double amount)
        {
            EnsureAddLabel();
            if (_addLabel == null) return;

            if (_gainFrame == Time.frameCount)
            {
                _frameGain += amount;
            }
            else
            {
                _frameGain = amount;
            }
            _gainFrame = Time.frameCount;

            _addLabel.text = "+" + WithdrawCopy.FormatCash(_frameGain);
            _addLabel.color = _addBaseColor;
            _addLabel.gameObject.SetActive(true);
            _addLabel.rectTransform.localPosition = new Vector3(_addOrigin.x, _addOrigin.y, 0f);
            _addStartTime = Time.unscaledTime;
            _addPlaying = true;
        }

        private void EnsureAddLabel()
        {
            if (_addLabel != null || _cashLabel == null)
            {
                return;
            }

            var go = new GameObject("FlyGainText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            go.transform.SetParent(transform, false);
            _addLabel = go.GetComponent<Text>();
            _addLabel.font = _cashLabel.font;
            _addLabel.fontSize = Mathf.Clamp(_cashLabel.fontSize, 18, 28);
            _addLabel.fontStyle = FontStyle.Bold;
            _addLabel.alignment = TextAnchor.MiddleCenter;
            _addLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _addLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _addLabel.raycastTarget = false;
            _addLabel.supportRichText = false;

            Outline outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(1f, 1f, 1f, 0.95f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            RectTransform rt = _addLabel.rectTransform;
            rt.sizeDelta = new Vector2(180f, 40f);

            Vector2 origin = (Vector2)((RectTransform)transform).InverseTransformPoint(_cashLabel.rectTransform.position);
            _addOrigin = origin + new Vector2(12f, -36f);

            // 预热避免首帧样式不同
            _addLabel.gameObject.SetActive(false);
        }

        private void TickAddLabel(float now)
        {
            if (!_addPlaying || _addLabel == null)
            {
                return;
            }

            float elapsed = now - _addStartTime;
            if (elapsed >= AddLabelHoldSeconds + AddLabelFadeSeconds)
            {
                _addLabel.gameObject.SetActive(false);
                _addPlaying = false;
                return;
            }

            if (elapsed < AddLabelHoldSeconds)
            {
                _addLabel.rectTransform.localPosition = new Vector3(_addOrigin.x, _addOrigin.y, 0f);
                _addLabel.color = _addBaseColor;
                return;
            }

            // Casual HeadBar.ShowAddMoneyAnim：0.45s OutQuad 上移 18 同时淡出
            float p = Mathf.Clamp01((elapsed - AddLabelHoldSeconds) / AddLabelFadeSeconds);
            float outQuad = 1f - (1f - p) * (1f - p);
            float y = _addOrigin.y + AddLabelRisePixels * outQuad;
            _addLabel.rectTransform.localPosition = new Vector3(_addOrigin.x, y, 0f);
            Color c = _addBaseColor;
            c.a = _addBaseColor.a * (1f - p);
            _addLabel.color = c;
        }

        private void CompleteAllFlightsImmediate()
        {
            for (int f = _flights.Count - 1; f >= 0; f--)
            {
                Flight flight = _flights[f];
                for (int i = 0; i < flight.Notes.Count; i++)
                {
                    if (!flight.Notes[i].Arrived)
                    {
                        flight.Notes[i].Arrived = true;
                        ReturnIcon(flight.Notes[i].Rect);
                    }
                }
            }
            _flights.Clear();
            _pendingPopup.Clear();

            if (_screen != null)
            {
                _screen.CashLabelLocked = false;
            }
            UpdateMoneyText();
        }

        private void OnDisable()
        {
            CompleteAllFlightsImmediate();
            if (_addLabel != null)
            {
                _addLabel.gameObject.SetActive(false);
                _addPlaying = false;
            }
        }
    }
}
