using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// 过渡界面 (TransitionScreen.prefab): "Processing withdrawal..." with a loading bar and a
    /// checklist that ticks off one line after another, then the stage's follow-up text and
    /// button. Runs on unscaled time because the game is paused underneath. The prefab carries four
    /// step rows; unused ones stay hidden.
    /// </summary>
    public sealed class TransitionScreen : UiView
    {
        [SerializeField] private Image _barFill;
        [SerializeField] private Image[] _checks;
        [SerializeField] private Text[] _lines;
        [SerializeField] private Text _finalText;
        [SerializeField] private Button _continue;
        [SerializeField] private Text _continueLabel;

        private Action _onDone;
        private bool _finished;

        public bool IsOpen { get; private set; }

        public static TransitionScreen Show(TransitionScreen prefab, Transform parent, string[] steps, string finalText, string buttonLabel, Action onDone)
        {
            TransitionScreen screen = Instantiate(prefab, parent, false);
            screen.Begin(steps, finalText, buttonLabel, onDone);
            return screen;
        }

        protected override void Collect()
        {
            _barFill = Find<Image>("Frame/Bar/Fill");
            _checks = new Image[4];
            _lines = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                _checks[i] = Find<Image>("Frame/Steps/Step" + i + "/Check");
                _lines[i] = Find<Text>("Frame/Steps/Step" + i + "/Text");
            }

            _finalText = Find<Text>("Frame/Final");
            _continue = Find<Button>("Frame/Continue");
            _continueLabel = Find<Text>("Frame/Continue/Label");
        }

        private void Begin(string[] steps, string finalText, string buttonLabel, Action onDone)
        {
            int count = Mathf.Min(steps.Length, _lines.Length);
            for (int i = 0; i < _lines.Length; i++)
            {
                bool used = i < count;
                _lines[i].transform.parent.gameObject.SetActive(used);
                if (!used)
                {
                    continue;
                }

                _lines[i].text = steps[i] ?? string.Empty;
                _lines[i].color = new Color(UiKit.Ink.r, UiKit.Ink.g, UiKit.Ink.b, 0.35f);
                _checks[i].enabled = false;
            }

            _barFill.fillAmount = 0f;
            _finalText.text = finalText ?? string.Empty;
            _continueLabel.text = buttonLabel ?? string.Empty;
            _finalText.gameObject.SetActive(false);
            _continue.gameObject.SetActive(false);
            _continue.onClick.RemoveAllListeners();
            _continue.onClick.AddListener(Finish);
            _onDone = onDone;
            _finished = false;
            IsOpen = true;
            StartCoroutine(Play(count));
        }

        private IEnumerator Play(int stepCount)
        {
            const float StepDuration = 0.55f;
            for (int i = 0; i < stepCount && IsOpen; i++)
            {
                yield return new WaitForSecondsRealtime(StepDuration);
                if (!IsOpen)
                {
                    yield break;
                }

                _checks[i].enabled = true;
                _lines[i].color = UiKit.Ink;
                _barFill.fillAmount = (i + 1f) / stepCount;
            }

            if (!IsOpen)
            {
                yield break;
            }

            _finalText.gameObject.SetActive(true);
            _continue.gameObject.SetActive(true);
        }

        private void Finish()
        {
            if (_finished)
            {
                return;
            }

            _finished = true;
            IsOpen = false;
            Action done = _onDone;
            Destroy(gameObject);
            done?.Invoke();
        }
    }
}
