using UnityEngine;
using UnityEngine.Rendering;

namespace Rivals.Battlefield
{
    internal sealed class PirateCombatEffects
    {
        private enum Shape { Burst, Slash, Shot, Foam, Sigil, Guard, Smoke, Chain, Aim }

        private sealed class Effect
        {
            public MeshRenderer art;
            public Vector3 from, to;
            public Vector2 size;
            public Color color;
            public Shape shape;
            public float start, lifetime, growth;
        }

        private sealed class DamageLabel
        {
            public TextMesh text, shadow;
            public Vector3 position;
            public Color color;
            public float start;
        }

        private const float DamageLifetime = .72f;
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int Phase = Shader.PropertyToID("_Phase");
        private static readonly int Style = Shader.PropertyToID("_Shape");
        private static readonly Color Gold = new Color32(255, 179, 69, 255);
        private static readonly Color Fire = new Color32(250, 96, 39, 255);
        private static readonly Color Sea = new Color32(66, 207, 243, 255);
        private static readonly Color Mist = new Color32(106, 179, 204, 255);
        private static readonly Color Haunted = new Color32(92, 232, 203, 255);
        private static readonly Color Coral = new Color32(254, 133, 119, 255);
        private static readonly Color Violet = new Color32(166, 126, 247, 255);
        private static readonly Color Danger = new Color32(250, 72, 77, 222);

        private readonly Effect[] pool = new Effect[32];
        private readonly DamageLabel[] damageLabels = new DamageLabel[16];
        private readonly MaterialPropertyBlock material = new();
        private readonly BattleGrid grid;
        private int cursor, damageCursor;

        public PirateCombatEffects(BattleGrid grid, Transform parent, Mesh mesh, Material artMaterial)
        {
            this.grid = grid;
            var root = new GameObject("Combat Effect Pool");
            root.transform.SetParent(parent, false);
            for (int i = 0; i < pool.Length; i++)
            {
                var item = new GameObject("Combat Effect", typeof(MeshFilter), typeof(MeshRenderer));
                item.transform.SetParent(root.transform, false);
                item.GetComponent<MeshFilter>().sharedMesh = mesh;
                var art = item.GetComponent<MeshRenderer>();
                art.sortingOrder = 80;
                art.sharedMaterial = artMaterial;
                art.shadowCastingMode = ShadowCastingMode.Off;
                art.receiveShadows = false;
                art.enabled = false;
                pool[i] = new Effect { art = art };
            }

            var damageRoot = new GameObject("Damage Number Pool").transform;
            damageRoot.SetParent(parent, false);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < damageLabels.Length; i++)
            {
                var label = MakeDamageText(damageRoot, font, 92);
                var shadow = MakeDamageText(label.transform, font, 91);
                shadow.transform.localPosition = new Vector3(.007f, -.009f, 0);
                label.gameObject.SetActive(false);
                damageLabels[i] = new DamageLabel { text = label, shadow = shadow };
            }
        }

        private Vector3 Center(Vector2Int cell) => grid.GetCellAnchor(cell.x, cell.y).position + Vector3.back * .14f;

        private static TextMesh MakeDamageText(Transform parent, Font font, int order)
        {
            var item = new GameObject("Damage Number", typeof(TextMesh));
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<TextMesh>();
            text.font = font;
            text.anchor = TextAnchor.MiddleCenter;
            text.fontStyle = FontStyle.Bold;
            text.fontSize = 48;
            text.richText = false;
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return text;
        }

        public void ShowDamage(Vector2Int cell, int amount, bool crew) => ShowDamage(Center(cell), amount, crew);

        private void ShowDamage(Vector3 position, int amount, bool crew)
        {
            if (amount <= 0) return;
            var label = damageLabels[damageCursor];
            damageCursor = (damageCursor + 1) % damageLabels.Length;
            label.start = Time.time;
            label.position = position + Vector3.up * (.30f * grid.CellSize.y);
            label.color = crew ? new Color32(255, 146, 124, 255) : new Color32(255, 231, 163, 255);
            label.text.text = $"-{amount}";
            label.shadow.text = label.text.text;
            float size = .06f * Mathf.Min(grid.CellSize.x, grid.CellSize.y);
            label.text.characterSize = size;
            label.shadow.characterSize = size;
            label.text.transform.position = label.position;
            label.text.gameObject.SetActive(true);
        }

        public void Windup(DefenseUnit unit, Vector2Int cell, float duration)
        {
            var from = Center(unit.Cell);
            var to = Center(cell);
            var ability = unit.Spec.ability;
            Color color = ColorFor(ability);
            if (!unit.Crew && unit.Cast == DefenseCast.Damage)
            {
                At(Shape.Aim, to, Danger, duration + .04f, new Vector2(.94f, .94f), 0, .05f);
                if (ability is BattleAbility.Keg or BattleAbility.Broadside or BattleAbility.Hull)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var splash = cell + Vector2Int.right * side;
                        if (PirateDefenseRun.Inside(splash)) At(Shape.Aim, Center(splash), new Color32(219, 74, 83, 170), duration + .04f, Vector2.one * .80f, 0, 0);
                    }
            }
            if (ability is BattleAbility.Chain or BattleAbility.Broadside or BattleAbility.Keg)
                Spawn(Shape.Shot, from, to, color, duration, new Vector2(.86f, .38f), Heading(from, to), 0, .05f);
            else if (ability is BattleAbility.Bind or BattleAbility.Delay)
            {
                float reach = Vector3.Distance(from, to) / Mathf.Max(.1f, grid.CellSize.x);
                At(Shape.Chain, (from + to) * .5f, color, duration + .12f, new Vector2(reach + .45f, .46f), Heading(from, to), .05f);
            }
            else At(Shape.Sigil, from, color, duration + .09f, Vector2.one * .76f, 8, .24f);
        }

        public void Impact(DefenseUnit unit, Vector2Int cell)
        {
            var from = Center(unit.Cell);
            var to = Center(cell);
            var ability = unit.Spec.ability;
            Color color = ColorFor(ability);
            float angle = Heading(from, to);
            switch (ability)
            {
                case BattleAbility.Chain:
                case BattleAbility.Broadside:
                case BattleAbility.Keg:
                    At(Shape.Burst, to, color, .44f, Vector2.one * 1.30f, angle, .62f);
                    Spawn(Shape.Smoke, to, to + Vector3.up * .14f, new Color32(175, 119, 100, 211), .67f,
                        new Vector2(1.16f, .94f), 0, .20f, .38f);
                    if (ability != BattleAbility.Keg) At(Shape.Burst, from, Gold, .23f, Vector2.one * .75f, angle, .36f);
                    break;
                case BattleAbility.Vault:
                    At(Shape.Slash, to, color, .35f, Vector2.one * 1.16f, angle - 19, .22f);
                    Spawn(Shape.Slash, to, to, Sea, .37f, Vector2.one * 1.06f, angle + 28, .08f, .34f);
                    break;
                case BattleAbility.Guard:
                    At(Shape.Guard, from, color, .55f, Vector2.one * 1.26f, 0, .26f);
                    At(Shape.Foam, to, Sea, .42f, Vector2.one * .97f, 0, .36f);
                    break;
                case BattleAbility.Hull:
                    At(Shape.Burst, to, color, .46f, new Vector2(1.62f, 1.07f), angle, .60f);
                    At(Shape.Foam, to, Mist, .56f, new Vector2(1.4f, .9f), 0, .26f);
                    break;
                case BattleAbility.Surge:
                    Spawn(Shape.Foam, from, to, color, .62f, new Vector2(1.48f, 1.21f), angle, 0, .46f);
                    At(Shape.Foam, to, Sea, .54f, new Vector2(1.22f, 1.08f), 0, .30f);
                    break;
                case BattleAbility.Bind:
                case BattleAbility.Delay:
                    At(Shape.Sigil, to, color, .48f, Vector2.one * 1.10f, 11, .32f);
                    At(Shape.Burst, to, Gold, .26f, Vector2.one * .67f, angle, .28f);
                    break;
                case BattleAbility.Bell:
                    At(Shape.Sigil, from, color, .58f, Vector2.one * 1.26f, 0, .44f);
                    Spawn(Shape.Sigil, to, to, Violet, .60f, Vector2.one * 1.09f, 9, .10f, .44f);
                    break;
                case BattleAbility.Graft:
                case BattleAbility.Bloom:
                case BattleAbility.Tax:
                    At(Shape.Sigil, to, color, .56f, Vector2.one * 1.17f, 11, .31f);
                    Spawn(Shape.Burst, to, to + Vector3.up * .11f, color, .34f, Vector2.one * .81f, 7, .055f, .37f);
                    break;
                default:
                    At(Shape.Slash, to, color, .33f, Vector2.one * 1.02f, angle, .26f);
                    break;
            }
        }

        public void Deployment(Vector2Int cell, bool crew)
        {
            var point = Center(cell);
            At(Shape.Foam, point, crew ? Sea : Coral, .52f, Vector2.one * 1.04f, 0, .49f);
            if (crew) At(Shape.Sigil, point, Gold, .53f, Vector2.one * .83f, 0, .32f);
        }

        public void Wake(Vector3 world)
        {
            world.z = -.14f;
            At(Shape.Foam, world, new Color32(116, 214, 246, 137), .37f, new Vector2(.74f, .42f), 0, .37f);
        }

        public void Hit(Vector2Int cell, bool shielded, bool lethal)
        {
            var point = Center(cell);
            At(shielded ? Shape.Guard : Shape.Burst, point, shielded ? Sea : Gold, lethal ? .45f : .29f,
                Vector2.one * (lethal ? 1.06f : .67f), 13, .44f);
        }

        public void Restore(Vector2Int cell)
        {
            At(Shape.Sigil, Center(cell), Haunted, .59f, Vector2.one * 1.05f, 0, .34f);
        }

        public void Breach(Vector3 atHull, int damage)
        {
            At(Shape.Burst, atHull, Fire, .55f, new Vector2(1.85f, 1.45f), 12, .48f);
            Spawn(Shape.Smoke, atHull, atHull + Vector3.up * .30f, new Color32(191, 107, 84, 216), .75f,
                new Vector2(1.74f, 1.15f), 0, .06f, .42f);
            ShowDamage(atHull, damage, true);
        }

        public void Wave(Vector3 center)
        {
            At(Shape.Foam, center, Sea, .72f, new Vector2(3.4f, 1.10f), 0, .47f);
            At(Shape.Sigil, center, Gold, .72f, new Vector2(1.25f, 1.05f), 2, .73f);
        }

        public void Reset()
        {
            foreach (var effect in pool) effect.art.enabled = false;
            foreach (var label in damageLabels) label.text.gameObject.SetActive(false);
        }

        public void Draw(float now, bool reducedMotion)
        {
            var cell = grid.CellSize;
            foreach (var effect in pool)
            {
                if (!effect.art.enabled) continue;
                float age = (now - effect.start) / effect.lifetime;
                if (age >= 1) { effect.art.enabled = false; continue; }
                float t = Mathf.Clamp01(age);
                float grow = 1 + effect.growth * (1 - (1 - t) * (1 - t));
                effect.art.transform.position = Vector3.Lerp(effect.from, effect.to, t);
                effect.art.transform.localScale = new Vector3(effect.size.x * cell.x * grow, effect.size.y * cell.y * grow, 1);
                material.SetColor(Tint, effect.color);
                material.SetFloat(Style, (float)effect.shape);
                material.SetFloat(Phase, t);
                effect.art.SetPropertyBlock(material);
            }

            foreach (var label in damageLabels)
            {
                if (!label.text.gameObject.activeSelf) continue;
                float progress = (now - label.start) / DamageLifetime;
                if (progress >= 1)
                {
                    label.text.gameObject.SetActive(false);
                    continue;
                }
                float alpha = Mathf.Clamp01((1 - progress) * 3);
                var tint = label.color;
                tint.a = alpha;
                label.text.color = tint;
                label.shadow.color = new Color(.06f, .035f, .025f, alpha);
                float rise = reducedMotion ? 0 : grid.CellSize.y * .32f * (1 - (1 - progress) * (1 - progress));
                label.text.transform.position = label.position + Vector3.up * rise;
            }
        }

        private void At(Shape shape, Vector3 center, Color color, float lifetime, Vector2 size, float heading, float growth) =>
            Spawn(shape, center, center, color, lifetime, size, heading, 0, growth);

        private void Spawn(Shape shape, Vector3 from, Vector3 to, Color color, float lifetime, Vector2 size,
            float heading, float delay, float growth)
        {
            var fx = pool[cursor];
            cursor = (cursor + 1) % pool.Length;
            fx.from = from;
            fx.to = to;
            fx.size = size;
            fx.color = color;
            fx.shape = shape;
            fx.start = Time.time + delay;
            fx.lifetime = lifetime;
            fx.growth = growth;
            fx.art.transform.SetPositionAndRotation(from, Quaternion.Euler(0, 0, heading));
            fx.art.transform.localScale = Vector3.zero;
            fx.art.enabled = true;
        }

        private static float Heading(Vector3 from, Vector3 to) => Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;

        private static Color ColorFor(BattleAbility ability) => ability switch
        {
            BattleAbility.Vault => new Color32(255, 233, 183, 255),
            BattleAbility.Keg or BattleAbility.Broadside => Fire,
            BattleAbility.Surge => Sea,
            BattleAbility.Bind => Haunted,
            BattleAbility.Delay => new Color32(249, 175, 64, 255),
            BattleAbility.Bloom or BattleAbility.Graft => Coral,
            BattleAbility.Tax => Violet,
            _ => Gold
        };
    }
}
