using MedievalCombat.Arena;
using MedievalCombat.Environment;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>Three torches beside your opponent: as many burn as he is good, one, two or three.</summary>
    public sealed class Torches : Spot
    {
        private const float Apart = 0.55f, Height = 1.75f;

        private readonly GameObject[] _flames = new GameObject[3];
        private readonly Light[] _glows = new Light[3];
        private int _burning = -1;
        private float _glowRange;
        private WeatherKind? _glowFor;

        /// <summary>How many burn.</summary>
        public int Burning => _burning;

        public override Vector3 Point => transform.position + Vector3.up * 1.5f;
        public override float Size => 0.6f;
        public override float Reach => 32f;
        public override float NameHeight => 1.1f;
        public override bool NeedsSight => true;
        public override string Title => "難度：" + DuelSettings.Label(DuelSettings.Difficulty);
        public override string Trait => "火把點越多，對手越強";
        public override string MineVerb => DuelSettings.Difficulty == DuelDifficulty.Hard ? "只留一支" : "多點一支";

        public override void UseMine()
        {
            DuelSettings.Difficulty = DuelSettings.Difficulty == DuelDifficulty.Hard ? DuelDifficulty.Easy : DuelSettings.Difficulty + 1;
        }

        public void Build(PropMaterials materials)
        {
            var wood = new MeshBuilder();
            var iron = new MeshBuilder();
            for (int i = 0; i < _flames.Length; i++)
            {
                var foot = new Vector3((i - 1) * Apart, 0f, 0f);
                wood.Cylinder(foot, Vector3.up, 0.035f, 0.045f, Height, 8);
                iron.Cylinder(foot + Vector3.up * (Height - 0.12f), Vector3.up, 0.05f, 0.11f, 0.2f, 10);
                var flame = new GameObject("Flame");
                flame.transform.SetParent(transform, false);
                flame.transform.localPosition = foot + Vector3.up * (Height + 0.08f);
                Flames.Fire(flame.transform, Vector3.zero, 0.16f, materials.Fire);
                _glows[i] = Flames.Glow(flame.transform, Vector3.up * 0.2f, 0.16f);
                _glowRange = _glows[i].range;
                _flames[i] = flame;
            }

            GameObject poles = Props.Piece(transform, "Poles", wood, materials.Wood);
            Props.Solid(poles, new Vector3(0f, Height * 0.5f, 0f), new Vector3(Apart * 2f + 0.1f, Height, 0.1f), Combat.SurfaceKind.Wood);
            Props.Piece(transform, "Baskets", iron, materials.Iron);
            Kindle();
        }

        private void Update()
        {
            Kindle(); // the quick list sets it too
            WeatherController weather = WeatherController.Active;
            if (weather != null && _glowFor != weather.Current)
            {
                _glowFor = weather.Current;
                foreach (Light glow in _glows) // in the dark they carry as far as the braziers do
                {
                    glow.range = _glowRange * weather.CurrentPreset.BrazierRangeScale;
                    glow.GetComponent<FireFlicker>().IntensityScale = weather.CurrentPreset.BrazierIntensityScale;
                }
            }
        }

        private void Kindle()
        {
            int burning = (int)DuelSettings.Difficulty + 1;
            if (burning == _burning)
            {
                return;
            }

            _burning = burning;
            for (int i = 0; i < _flames.Length; i++)
            {
                _flames[i].SetActive(i < burning);
            }
        }
    }
}
