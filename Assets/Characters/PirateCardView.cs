using Rivals.Battlefield;
using Rivals.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Rivals.Characters
{
    public sealed class PirateCardView : MonoBehaviour
    {
        [SerializeField] private Image portrait;
        [SerializeField] private Text title;
        [SerializeField] private Text faction;
        private Text range, role;

        public void Bind(PirateUnitProfile unit)
        {
            portrait.sprite = unit.Portrait;
            title.text = unit.DisplayName;
            SetPortraitDim(1);
            RivalsUiTheme.UseDisplay(title);
            bool crew = unit.Faction == PirateFaction.Crew;
            SetFooter(crew ? "CREW" : "ENEMY", crew ? new Color32(141, 234, 233, 255) : new Color32(247, 160, 148, 255));
        }

        internal void SetBattleDetails(BattleUnitSpec unit)
        {
            if (!role) role = FindOrCreateBadge("Crew Role", .065f, .235f, 24);
            if (!range) range = FindOrCreateBadge("Attack Range", .60f, .945f, 20);
            var (caption, tint) = unit.ability switch
            {
                BattleAbility.Chain => ("✦", new Color32(255, 190, 107, 255)),
                BattleAbility.Guard => ("■", new Color32(125, 221, 255, 255)),
                BattleAbility.Delay => ("+", new Color32(168, 240, 184, 255)),
                BattleAbility.Vault => ("▲", new Color32(255, 169, 160, 255)),
                _ => ("◆", new Color32(255, 201, 113, 255))
            };
            role.text = caption;
            role.color = tint;
            range.text = unit.reach == 1 ? "1 TILE" : $"{unit.reach} TILES";
        }

        private Text FindOrCreateBadge(string name, float left, float right, int maxSize)
        {
            var saved = transform.Find($"{name}/Label");
            if (saved && saved.TryGetComponent<Text>(out var existing)) return existing;
            var badge = RivalsUiTheme.Box(name, transform, left, .83f, right, .949f);
            RivalsUiTheme.Plate(badge);
            return RivalsUiTheme.Label(RivalsUiTheme.Box("Label", badge, .045f, .06f, .955f, .93f),
                faction.font, "", maxSize, RivalsUiTheme.Cream);
        }

        internal void SetPortraitDim(float brightness) => portrait.color = new Color(brightness, brightness, brightness, 1);

        public void SetFooter(string text, Color color)
        {
            faction.text = text;
            faction.color = color;
        }
    }
}
