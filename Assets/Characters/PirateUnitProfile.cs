using UnityEngine;

namespace Rivals.Characters
{
    public enum PirateFaction
    {
        Crew,
        Enemy
    }

    public sealed class PirateUnitProfile : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField] private PirateFaction faction;
        [SerializeField] private string signatureName;
        [SerializeField, TextArea] private string signatureDescription;
        [SerializeField] private Sprite portrait;
        [SerializeField] private PirateUnitAnimator unitPrefab;

        public string DisplayName => displayName;
        public PirateFaction Faction => faction;
        public string SignatureName => signatureName;
        public string SignatureDescription => signatureDescription;
        public Sprite Portrait => portrait;
        public PirateUnitAnimator UnitPrefab => unitPrefab;
    }
}
