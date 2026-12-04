using AlicizaX.Input;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLogic.UI
{
    public sealed class UIAlertButtonPrompt : InputGlyphBehaviourBase
    {
        [SerializeField] private GameObject _desktopFace;
        [SerializeField] private Image _gamepadIcon;
        [SerializeField] private Sprite _emptyKeycap;
        [SerializeField] private TMP_Text _controlName;

        protected override void RefreshGlyph()
        {
            InputGlyphInfo glyph = UXInput.Watch.CurrentInputType == InputWatch.InputType.Gamepad
                ? ResolveGlyph()
                : default;
            bool showGamepad = glyph.ControlPath.Length > 0;
            _desktopFace.SetActive(!showGamepad);
            _gamepadIcon.gameObject.SetActive(showGamepad);
            if (!showGamepad) return;

            bool hasSprite = glyph.Sprite != null;
            _gamepadIcon.sprite = hasSprite ? glyph.Sprite : _emptyKeycap;
            _controlName.gameObject.SetActive(!hasSprite);
            if (!hasSprite) _controlName.SetText(glyph.DisplayName);
        }
    }
}
