using UnityEngine;
using UnityEngine.UI;

namespace Rivals.Characters
{
    public sealed class PirateCardView : MonoBehaviour
    {
        [SerializeField] private Image portrait;
        [SerializeField] private Text title;
        [SerializeField] private Text faction;

        public void Bind(PirateUnitProfile unit)
        {
            portrait.sprite = unit.Portrait;
            title.text = unit.DisplayName;
            bool crew = unit.Faction == PirateFaction.Crew;
            SetFooter(crew ? "CREW" : "ENEMY", crew ? new Color32(141, 234, 233, 255) : new Color32(247, 160, 148, 255));
        }

        public void SetFooter(string text, Color color)
        {
            faction.text = text;
            faction.color = color;
        }
    }
}
