using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    public enum GameButtonTexture
    {
        Green = 0,
        Claim = 1,
    }

    /// <summary>
    /// 通用按钮组件（GameButton.prefab）：可配置按钮纹理（btn_green / btn_claim）以及是否带 RV 激励视频图标。
    /// 按钮根节点带 Button + Image，子节点固定为 Icon（ic_ad）与 Label（Text）。
    /// </summary>
    public sealed class GameButton : MonoBehaviour
    {
        [SerializeField] private GameButtonTexture _texture = GameButtonTexture.Green;
        [SerializeField] private bool _hasRv = false;
        [Tooltip("开启后只同步 RV 图标显隐，不覆盖按钮自身的背景 Sprite（用于实例自定义按钮皮肤）。")]
        [SerializeField] private bool _useCustomBackground = false;

        [Header("自动关联引用")]
        [SerializeField] private Image _background;
        [SerializeField] private GameObject _rvIcon;
        [SerializeField] private Sprite _greenSprite;
        [SerializeField] private Sprite _claimSprite;

        public GameButtonTexture Texture
        {
            get => _texture;
            set
            {
                _texture = value;
                Apply();
            }
        }

        public bool HasRv
        {
            get => _hasRv;
            set
            {
                _hasRv = value;
                Apply();
            }
        }

        public void Configure(GameButtonTexture texture, bool hasRv)
        {
            _texture = texture;
            _hasRv = hasRv;
            Apply();
        }

        public void Apply()
        {
            if (_background == null)
            {
                _background = GetComponent<Image>();
            }
            if (_rvIcon == null)
            {
                Transform icon = transform.Find("Icon");
                if (icon != null) _rvIcon = icon.gameObject;
            }

            if (_background != null && !_useCustomBackground)
            {
                Sprite sprite = _texture == GameButtonTexture.Claim ? _claimSprite : _greenSprite;
                if (sprite != null) _background.sprite = sprite;
            }

            if (_rvIcon != null && _rvIcon.activeSelf != _hasRv)
            {
                _rvIcon.SetActive(_hasRv);
            }
        }

        private void Awake()
        {
            Apply();
        }

        private void OnEnable()
        {
            Apply();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            Apply();
        }
#endif
    }
}
