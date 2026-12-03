using Rivals.Harbor;
using UnityEngine;

namespace Rivals.Battlefield
{
    [ExecuteAlways]
    public sealed class PirateEnvironment : MonoBehaviour
    {
        [SerializeField] private BattleGrid grid;
        [SerializeField] private SpriteRenderer northShip, southShip;
        [SerializeField] private Transform northWake, southWake;
        [SerializeField] private SpriteRenderer[] floatingProps;
        [SerializeField] private Renderer sea;
        [SerializeField] private Texture2D seaVoyages;
        private float crewImpactUntil, crewImpactStrength;
        private MaterialPropertyBlock water;
        private static readonly int Pennant = Shader.PropertyToID("_AdmiralPennant");
        private float current = 1;
        private bool waterReduced;

        public void ShakeCrewShip(bool critical)
        {
            float remaining = Mathf.Clamp01((crewImpactUntil - Time.time) / .28f) * crewImpactStrength;
            crewImpactUntil = Time.time + .28f;
            crewImpactStrength = Mathf.Max(remaining, critical ? 1 : .42f);
        }

        public void ApplyVoyage(VoyageMission mission)
        {
            if (southShip && VoyageProgress.HasPennant)
            {
                var pennant = new MaterialPropertyBlock();
                southShip.GetPropertyBlock(pennant);
                pennant.SetFloat(Pennant, 1);
                southShip.SetPropertyBlock(pennant);
            }
            if (!sea) return;
            water ??= new MaterialPropertyBlock();
            sea.GetPropertyBlock(water);
            current = mission?.Sea.Current ?? sea.sharedMaterial.GetFloat("_FlowSpeed");
            if (mission != null && seaVoyages)
            {
                var paint = VoyageCampaign.PaintRect(mission.SeaIndex);
                water.SetTexture("_VoyagePaint", seaVoyages);
                water.SetVector("_VoyageRect", new Vector4(paint.x, paint.y, paint.width, paint.height));
                water.SetFloat("_VoyageStrength", 1);
                water.SetColor("_CurrentTint", mission.Sea.Tint);
            }
            else water.SetFloat("_VoyageStrength", 0);
            VoyageSettings.Changed -= ApplyMotion;
            VoyageSettings.Changed += ApplyMotion;
            ApplyMotion();
        }

        private void ApplyMotion()
        {
            if (!sea || water == null) return;
            waterReduced = VoyageSettings.ReducedMotion;
            water.SetFloat("_FlowSpeed", waterReduced ? 0 : current);
            sea.SetPropertyBlock(water);
        }

        private void OnDestroy() => VoyageSettings.Changed -= ApplyMotion;

        private void LateUpdate()
        {
            if (grid == null || grid.CellSize.y <= 0) return;
            var cell = grid.CellSize;
            float t = Application.isPlaying && !waterReduced ? Time.time : 0;
            float center = grid.transform.position.y;
            float width = cell.x * BattleGrid.Columns;
            PlaceShip(northShip, northWake, 1, center, width, cell.y, t);
            PlaceShip(southShip, southWake, -1, center, width, cell.y, t + 2.1f);
            for (int index = 0; index < floatingProps.Length; index++)
            {
                float side = index % 2 == 0 ? -1 : 1;
                var prop = floatingProps[index];
                float bob = Mathf.Sin(t * .73f + index * 1.3f);
                float x = grid.transform.position.x + side * (width * .5f + cell.x * .33f);
                float y = center + cell.y * (2.6f - index * 1.6f);
                prop.transform.position = new Vector3(x + .035f * bob, y + .065f * bob, .55f);
                prop.transform.rotation = Quaternion.Euler(0, 0, ((index * 23) % 55) - 22 + 4 * bob);
                var size = (index == 3 ? .60f : .47f) * cell.x;
                prop.transform.localScale = Vector3.one * (size / Mathf.Max(prop.sprite.bounds.size.x, prop.sprite.bounds.size.y));
            }
        }

        private void PlaceShip(SpriteRenderer ship, Transform wake, float direction, float center, float width, float height, float time)
        {
            float bob = Mathf.Sin(time * .78f) * .055f;
            float impact = direction < 0 && !waterReduced
                ? Mathf.Clamp01((crewImpactUntil - Time.time) / .28f) * crewImpactStrength : 0;
            float recoil = impact * Mathf.Sin(Time.time * 62f) * .085f;
            float shore = center + direction * height * 4;
            float shipHeight = height * 1.54f;
            float shipWidth = width * 1.52f;
            ship.transform.position = new Vector3(grid.transform.position.x + bob * .70f + recoil,
                shore + direction * (shipHeight * .50f + .065f) + bob, .18f);
            ship.transform.rotation = Quaternion.Euler(0, 0, bob * 17f + recoil * 20f);
            ship.transform.localScale = new Vector3(shipWidth / ship.sprite.bounds.size.x, shipHeight / ship.sprite.bounds.size.y, 1);
            wake.position = new Vector3(ship.transform.position.x, shore + direction * .06f + bob, .45f);
            wake.localScale = new Vector3(shipWidth * 1.02f, direction * height * .96f, 1);
        }
    }
}
