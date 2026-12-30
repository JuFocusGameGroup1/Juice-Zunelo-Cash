using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Withdraw;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// 钞票飞入顶部金额的动效（参考点连线游戏）：一叠钞票从来源位置沿弧线连续飞进 Cash/Icon，
    /// 每飞达一张顶部金额累加一小步，全部到达后弹出 "+$金额" 绿色飘字并轻弹金额文本。
    /// CashFlyLayer 放在最顶层（所有弹窗与遮罩之上、不接收射线），渲染前在 LateUpdate 统一覆盖金额文本避免回跳闪烁。
    /// </summary>
    public sealed class CashFlyEffect : MonoBehaviour
    {
        private const int NotesPerBatch = 12;
        private const float NoteStagger = 0.045f;
        private const float NoteFlySeconds = 0.55f;
        private const float FloatTextSeconds = 0.85f;

        private sealed class NoteItem
        {
            public RectTransform Rect;
            public bool Arrived;
        }

        private sealed class Batch
        {
            public double Amount;
            public float StartTime;
            public Vector2 StartLocal;
            public Vector2 ControlLocal;
            public Vector2 TargetLocal;
            public readonly List<NoteItem> Notes = new List<NoteItem>(NotesPerBatch);
        }

        private sealed class FloatingLabel
        {
            public RectTransform Rect;
            public Text Label;
            public Vector2 StartLocal;
            public float StartTime;
        }

        private readonly List<Batch> _batches = new List<Batch>();
        private readonly List<FloatingLabel> _floats = new List<FloatingLabel>();
        private Sprite _cashSprite;
        private Func<double> _getBalance;
        private RectTransform _targetIcon;
        private Text _cashLabel;
        private Vector3 _cashBaseScale = Vector3.one;
        private float _cashPunch;

        public static CashFlyEffect Attach(RectTransform parent, GameScreen screen, Func<double> getBalance)
        {
            var go = new GameObject("CashFlyLayer", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.SetAsLastSibling();

            var effect = go.AddComponent<CashFlyEffect>();
            effect.Configure(screen, getBalance);
            return effect;
        }

        private void Configure(GameScreen screen, Func<double> getBalance)
        {
            _getBalance = getBalance;
            if (screen == null)
            {
                return;
            }

            _cashLabel = screen.CashLabel;
            if (_cashLabel != null)
            {
                _cashBaseScale = _cashLabel.rectTransform.localScale;
            }

            _targetIcon = screen.CashTarget;
            if (_targetIcon != null)
            {
                _cashSprite = _targetIcon.GetComponent<Image>()?.sprite;
            }
        }

        public void Play(double amount, Vector2 startLocal)
        {
            if (amount <= 0d || _cashLabel == null || _cashSprite == null || _targetIcon == null)
            {
                return;
            }

            transform.SetAsLastSibling();
            Vector2 targetLocal = ScreenToLocal(_targetIcon.position);
            Vector2 mid = Vector2.Lerp(startLocal, targetLocal, 0.45f);
            Vector2 bend = new Vector2((targetLocal.x - startLocal.x) * 0.25f - 30f, Mathf.Max(60f, Mathf.Abs(targetLocal.y - startLocal.y) * 0.28f));

            var batch = new Batch
            {
                Amount = amount,
                StartTime = Time.unscaledTime,
                StartLocal = startLocal,
                ControlLocal = mid + bend,
                TargetLocal = targetLocal
            };

            for (int i = 0; i < NotesPerBatch; i++)
            {
                var noteGo = new GameObject("Note" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                noteGo.transform.SetParent(transform, false);
                Image img = noteGo.GetComponent<Image>();
                img.sprite = _cashSprite;
                img.raycastTarget = false;
                img.preserveAspect = true;
                RectTransform noteRt = (RectTransform)noteGo.transform;
                noteRt.sizeDelta = new Vector2(34f, 28f);
                noteRt.anchoredPosition = startLocal;
                noteRt.localScale = Vector3.one * 0.9f;
                noteRt.gameObject.SetActive(false);
                batch.Notes.Add(new NoteItem { Rect = noteRt });
            }

            _batches.Add(batch);
        }

        private Vector2 ScreenToLocal(Vector3 worldPosition)
        {
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(null, worldPosition);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screenPos, null, out Vector2 local))
            {
                return local;
            }
            return Vector2.zero;
        }

        public static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        private void LateUpdate()
        {
            TickBatches(Time.unscaledTime);
            TickFloatingLabels(Time.unscaledTime);
            TickCashPulse(Time.unscaledDeltaTime);
        }

        private void TickBatches(float now)
        {
            double undelivered = 0d;
            bool anyActive = _batches.Count > 0;

            for (int b = _batches.Count - 1; b >= 0; b--)
            {
                Batch batch = _batches[b];
                float localTime = now - batch.StartTime;
                int arrivedCount = 0;
                int totalCount = batch.Notes.Count;

                for (int i = 0; i < totalCount; i++)
                {
                    NoteItem item = batch.Notes[i];
                    if (item.Arrived)
                    {
                        arrivedCount++;
                        continue;
                    }

                    float u = (localTime - i * NoteStagger) / NoteFlySeconds;
                    if (u <= 0f)
                    {
                        item.Rect.gameObject.SetActive(false);
                        continue;
                    }

                    if (u >= 1f)
                    {
                        item.Arrived = true;
                        item.Rect.gameObject.SetActive(false);
                        arrivedCount++;
                        _cashPunch = 1f;
                        continue;
                    }

                    item.Rect.gameObject.SetActive(true);
                    float eased = Mathf.SmoothStep(0f, 1f, u);
                    Vector2 pos = Bezier(batch.StartLocal, batch.ControlLocal, batch.TargetLocal, eased);
                    item.Rect.anchoredPosition = pos;
                    item.Rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI) * 12f);
                    item.Rect.localScale = Vector3.one * Mathf.Lerp(1.05f, 0.85f, u);
                }

                undelivered += batch.Amount * (1d - (double)arrivedCount / Mathf.Max(1, totalCount));

                if (arrivedCount >= totalCount)
                {
                    SpawnFloatingLabel(batch);
                    for (int i = 0; i < batch.Notes.Count; i++)
                    {
                        if (batch.Notes[i].Rect != null)
                        {
                            Destroy(batch.Notes[i].Rect.gameObject);
                        }
                    }
                    _batches.RemoveAt(b);
                }
            }

            if (_cashLabel != null && anyActive && _getBalance != null)
            {
                _cashLabel.text = WithdrawCopy.FormatCash(Math.Max(0d, _getBalance() - undelivered));
            }
        }

        private void TickCashPulse(float dt)
        {
            if (_cashLabel == null)
            {
                return;
            }

            if (_batches.Count > 0)
            {
                _cashLabel.rectTransform.localScale = _cashBaseScale * 1.04f;
                return;
            }

            if (_cashPunch > 0.001f)
            {
                _cashPunch = Mathf.MoveTowards(_cashPunch, 0f, dt * 4f);
                float pulse = Mathf.Sin(_cashPunch * Mathf.PI) * 0.12f;
                _cashLabel.rectTransform.localScale = _cashBaseScale * (1f + pulse);
            }
            else
            {
                _cashLabel.rectTransform.localScale = _cashBaseScale;
            }
        }

        private void SpawnFloatingLabel(Batch batch)
        {
            var go = new GameObject("FlyGainText", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            go.transform.SetParent(transform, false);
            Text label = go.GetComponent<Text>();
            label.font = _cashLabel.font;
            label.fontSize = Mathf.Clamp(_cashLabel.fontSize, 18, 26);
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.supportRichText = false;
            label.color = new Color(0.18f, 0.62f, 0.12f, 1f);
            label.text = "+" + WithdrawCopy.FormatCash(batch.Amount);

            Outline outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(1f, 1f, 1f, 0.95f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            RectTransform rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(180f, 40f);
            Vector2 startPos = batch.TargetLocal + new Vector2(30f, 30f);
            rt.anchoredPosition = startPos;

            _floats.Add(new FloatingLabel { Rect = rt, Label = label, StartLocal = startPos, StartTime = Time.unscaledTime });
        }

        private void TickFloatingLabels(float now)
        {
            if (_floats.Count == 0)
            {
                return;
            }

            for (int i = _floats.Count - 1; i >= 0; i--)
            {
                FloatingLabel f = _floats[i];
                float t = (now - f.StartTime) / FloatTextSeconds;
                if (t >= 1f)
                {
                    if (f.Label != null) Destroy(f.Label.gameObject);
                    _floats.RemoveAt(i);
                    continue;
                }

                if (f.Rect != null)
                {
                    float rise = Mathf.SmoothStep(0f, 1f, t);
                    f.Rect.anchoredPosition = f.StartLocal + new Vector2(0f, Mathf.Lerp(0f, 34f, rise));
                    Color c = f.Label.color;
                    c.a = t < 0.45f ? 1f : Mathf.Clamp01(1f - (t - 0.45f) / 0.55f);
                    f.Label.color = c;
                }
            }
        }

        private void OnDisable()
        {
            for (int b = 0; b < _batches.Count; b++)
            {
                foreach (NoteItem item in _batches[b].Notes)
                {
                    if (item.Rect != null) Destroy(item.Rect.gameObject);
                }
            }
            _batches.Clear();
            if (_cashLabel != null)
            {
                _cashLabel.rectTransform.localScale = _cashBaseScale;
            }
        }
    }
}
