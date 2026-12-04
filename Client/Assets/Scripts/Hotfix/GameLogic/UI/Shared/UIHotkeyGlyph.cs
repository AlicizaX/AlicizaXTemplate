using AlicizaX.Input;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLogic.UI
{
    public sealed class UIHotkeyGlyph : InputGlyphBehaviourBase
    {
        [SerializeField] private Image _image;
        [SerializeField] private TMP_Text _fallbackLabel;

        protected override void RefreshGlyph()
        {
            if (_image == null)
                return;

            InputGlyphInfo glyph = ResolveGlyph();
            bool hasSprite = glyph.Sprite != null;
            if (_fallbackLabel != null)
            {
                _fallbackLabel.enabled = !hasSprite;
                if (!hasSprite) _fallbackLabel.SetText(glyph.DisplayName);
            }
            else if (!hasSprite)
            {
                var action = ResolveAction();
                Debug.LogWarning($"[UIHotkeyGlyph] No sprite for action '{action?.name ?? "<unassigned>"}', binding '{glyph.ControlPath}', profile '{CurrentProfileId}'.", this);
            }

            _image.sprite = glyph.Sprite;
            _image.enabled = hasSprite;
        }
    }
}
