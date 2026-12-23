using System;
using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// Plays the fight's sounds from a <see cref="SoundLibrary"/>: blows by what they strike, blocks,
    /// parries and clashes, swings, cries of pain and death, footsteps by the ground underfoot, the
    /// crowd in the colosseum and the duel's result. Modelled on SagaBurst's combat soundscape: one
    /// clip per kind of sound with a few takes, a little random pitch so repeats differ, voices placed
    /// in 3D where the sound happens and fading with distance, and a cap on how many of each kind
    /// play at once. A sound with no clip in the library plays nothing, so the game runs silent or
    /// with any subset of clips.
    /// </summary>
    public sealed class CombatAudio : MonoBehaviour
    {
        [SerializeField] private SoundLibrary library;
        [Tooltip("Metres walked between two footsteps.")]
        [SerializeField, Min(0.2f)] private float stride = 0.75f;
        [Tooltip("Positional sounds stop getting quieter at this distance (m); they are faint well before it.")]
        [SerializeField, Min(5f)] private float audibleDistance = 45f;

        private const int PoolSize = 24;
        private const float RefreshSeconds = 1f;
        private const float GroundRay = 1.5f;
        /// <summary>Hits at or above this damage make the crowd roar.</summary>
        private const float BigHitDamage = 40f;
        /// <summary>A fighter moved further than this in one frame was placed (spawn, respawn), not walking.</summary>
        private const float TeleportDistance = 3f;

        private enum Kind { Impact, Block, Whoosh, Cry, Step, Cheer, Result }

        private static readonly Dictionary<Kind, int> MaxVoices = new Dictionary<Kind, int>
        {
            { Kind.Impact, 6 }, { Kind.Block, 4 }, { Kind.Whoosh, 4 }, { Kind.Cry, 3 }, { Kind.Step, 4 }, { Kind.Cheer, 1 }, { Kind.Result, 1 },
        };

        private sealed class Voice
        {
            public AudioSource Source;
            public Kind Kind;
        }

        private sealed class Fighter
        {
            public Vector3 LastStep;
            public Health Health;
            public Action<SwingDirection> Swing;
            public Action Thrust;
            public Action Draw;
            public Action<Arrow> Shot;
            public Action Bash;
            public Action Kick;
            public Action<Health, HitInfo> Damaged;
            public Action<Health, HitInfo> Died;
        }

        private readonly List<Voice> _voices = new List<Voice>();
        private readonly Dictionary<MeleeCombatant, Fighter> _fighters = new Dictionary<MeleeCombatant, Fighter>();
        private readonly List<MeleeCombatant> _gone = new List<MeleeCombatant>();
        private AudioSource _crowd;
        private AudioSource _weatherLoop;
        private SoundId? _weatherSound;
        private DuelMatch _match;
        private float _nextRefresh;

        /// <summary>Raised for every sound that starts playing (for tests and debugging).</summary>
        public event Action<SoundId, Vector3> Played;

        public SoundLibrary Library
        {
            get => library;
            set => library = value;
        }

        /// <summary>Voices playing now, the crowd loop excluded.</summary>
        public int ActiveVoices
        {
            get
            {
                int count = 0;
                foreach (Voice voice in _voices)
                {
                    if (voice.Source != null && voice.Source.isPlaying)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        private void OnEnable()
        {
            MeleeCombatant.AnyHitLanded += OnHitLanded;
            MeleeCombatant.AnyContact += OnContact;
            GamePause.Changed += OnPauseChanged;
            WeatherController.AnyWeatherApplied += OnWeatherApplied;
            _nextRefresh = 0f;
        }

        private void OnDisable()
        {
            MeleeCombatant.AnyHitLanded -= OnHitLanded;
            MeleeCombatant.AnyContact -= OnContact;
            GamePause.Changed -= OnPauseChanged;
            WeatherController.AnyWeatherApplied -= OnWeatherApplied;
            AudioListener.pause = false;
            foreach (KeyValuePair<MeleeCombatant, Fighter> pair in _fighters)
            {
                Unhook(pair.Key, pair.Value);
            }

            _fighters.Clear();
            if (_match != null)
            {
                _match.Decided -= OnDuelDecided;
                _match = null;
            }

            if (_crowd != null)
            {
                _crowd.Stop();
            }

            if (_weatherLoop != null)
            {
                _weatherLoop.Stop();
            }

            _weatherSound = null;
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + RefreshSeconds;
                Refresh();
            }

            Footsteps();
        }

        /// <summary>Plays <paramref name="id"/> at <paramref name="position"/>; false when it has no clip or its kind is at its cap.</summary>
        public bool Play(SoundId id, Vector3 position) => Play(id, position, 1f);

        private bool Play(SoundId id, Vector3 position, float volumeScale)
        {
            if (library == null)
            {
                return false;
            }

            if (!library.TryPick(id, out AudioClip clip, out float volume, out float spread)
                && !(id == SoundId.HitStraw && library.TryPick(SoundId.HitWood, out clip, out volume, out spread)))
            {
                return false; // straw falls back to wood until it has a clip of its own
            }

            Kind kind = KindOf(id);
            Voice voice = FreeVoice(kind);
            if (voice == null)
            {
                return false;
            }

            AudioSource source = voice.Source;
            voice.Kind = kind;
            bool positional = kind != Kind.Cheer && kind != Kind.Result;
            source.transform.position = position;
            source.spatialBlend = positional ? 1f : 0f;
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume * volumeScale);
            source.pitch = 1f + UnityEngine.Random.Range(-spread, spread);
            source.Play();
            Played?.Invoke(id, position);
            return true;
        }

        // ------------------------------------------------------------------ triggers

        private void OnHitLanded(MeleeCombatant attacker, HitInfo hit, HitZone zone)
        {
            SurfaceKind surface = zone != null ? zone.Surface : SurfaceKind.Flesh;
            bool blunt = hit.Kind == AttackKind.Kick || hit.Kind == AttackKind.Bash || hit.ShaftHit;
            SoundId id = blunt ? SoundId.Thud
                : hit.Kind == AttackKind.Shot && surface != SurfaceKind.Flesh ? SoundId.ArrowHit
                : ImpactFor(surface);
            Play(id, hit.Point);
            // Health has taken the blow before this event, so a kill reads as dead here.
            bool killed = zone != null && zone.Owner != null && zone.Owner.IsDead;
            // Non-combatant fleshy bodies (such as town villagers) are not in _fighters, so voice their pain/death here.
            if (surface == SurfaceKind.Flesh && zone != null && zone.Owner != null && zone.Owner.GetComponent<MeleeCombatant>() == null)
            {
                Play(killed ? SoundId.Death : SoundId.Pain, zone.Owner.transform.position + Vector3.up * 1.4f);
            }

            if (surface == SurfaceKind.Flesh && (killed || hit.Damage >= BigHitDamage) && _crowd != null)
            {
                Play(SoundId.CrowdCheer, transform.position, 0.8f);
            }
        }

        private void OnContact(CombatContact contact)
        {
            if (contact.ByArrow && contact.Surface != SurfaceKind.Stone && contact.Surface != SurfaceKind.Metal)
            {
                Play(SoundId.ArrowHit, contact.Point);
                return;
            }

            switch (contact.Type)
            {
                case ContactType.Parried:
                    // Steel on steel rings; a parry on a wooden shield knocks like any blow on wood.
                    Play(contact.Surface == SurfaceKind.Metal ? SoundId.Parry : ImpactFor(contact.Surface), contact.Point);
                    break;
                case ContactType.Blocked:
                case ContactType.GuardBroken:
                    Play(contact.Surface == SurfaceKind.Metal ? SoundId.Block : ImpactFor(contact.Surface), contact.Point);
                    break;
                case ContactType.Clash:
                    Play(SoundId.Block, contact.Point);
                    break;
                case ContactType.Environment:
                    Play(ImpactFor(contact.Surface), contact.Point);
                    break;
            }
        }

        /// <summary>The pause menu silences every sound, the crowd included, until play resumes.</summary>
        private static void OnPauseChanged(bool paused) => AudioListener.pause = paused;

        private void OnDuelDecided(bool playerWon)
        {
            Play(playerWon ? SoundId.Victory : SoundId.Defeat, transform.position);
            if (_crowd != null)
            {
                // The end of the duel gets the full roar, even over a cheer for an earlier blow.
                Stop(Kind.Cheer);
                Play(SoundId.CrowdCheer, transform.position);
            }
        }

        private static SoundId ImpactFor(SurfaceKind surface)
        {
            switch (surface)
            {
                case SurfaceKind.Flesh: return SoundId.HitFlesh;
                case SurfaceKind.Metal: return SoundId.HitMetal;
                case SurfaceKind.Wood: return SoundId.HitWood;
                case SurfaceKind.Straw: return SoundId.HitStraw;
                case SurfaceKind.Dirt: return SoundId.Thud; // the sand
                default: return SoundId.HitStone;
            }
        }

        private static Kind KindOf(SoundId id)
        {
            switch (id)
            {
                case SoundId.Block:
                case SoundId.Parry:
                    return Kind.Block;
                case SoundId.Whoosh:
                    return Kind.Whoosh;
                case SoundId.Pain:
                case SoundId.Death:
                    return Kind.Cry;
                case SoundId.StepSand:
                case SoundId.StepStone:
                    return Kind.Step;
                case SoundId.Victory:
                case SoundId.Defeat:
                    return Kind.Result;
                case SoundId.CrowdCheer:
                case SoundId.CrowdLoop:
                case SoundId.WeatherRain:
                case SoundId.WeatherSnow:
                case SoundId.WeatherNight:
                    return Kind.Cheer;
                default:
                    return Kind.Impact;
            }
        }

        // ------------------------------------------------------------------ fighters, crowd, match

        /// <summary>Picks up new fighters, the duel and the colosseum; drops destroyed fighters.</summary>
        private void Refresh()
        {
            foreach (MeleeCombatant combatant in FindObjectsByType<MeleeCombatant>())
            {
                if (!_fighters.ContainsKey(combatant))
                {
                    _fighters.Add(combatant, Hook(combatant));
                }
            }

            _gone.Clear();
            foreach (KeyValuePair<MeleeCombatant, Fighter> pair in _fighters)
            {
                if (pair.Key == null)
                {
                    _gone.Add(pair.Key);
                }
            }

            foreach (MeleeCombatant gone in _gone)
            {
                Unhook(gone, _fighters[gone]);
                _fighters.Remove(gone);
            }

            if (_match == null)
            {
                _match = FindAnyObjectByType<DuelMatch>();
                if (_match != null)
                {
                    _match.Decided += OnDuelDecided;
                }
            }

            bool inColosseum = FindAnyObjectByType<Colosseum>() != null;
            // While paused the crowd is only paused with the listener; don't restart it.
            if (inColosseum && !GamePause.IsPaused && (_crowd == null || !_crowd.isPlaying))
            {
                StartCrowd();
            }

            WeatherController weather = WeatherController.Active;
            if (weather != null && !GamePause.IsPaused)
            {
                SyncWeatherLoop(weather.CurrentPreset.AmbientSound);
            }
        }

        private void OnWeatherApplied(WeatherKind weather)
        {
            SyncWeatherLoop(WeatherPreset.For(weather).AmbientSound);
        }

        private void SyncWeatherLoop(SoundId? desired)
        {
            if (desired == _weatherSound && (_weatherLoop == null || desired == null || _weatherLoop.isPlaying))
            {
                return;
            }

            _weatherSound = desired;
            if (!desired.HasValue)
            {
                if (_weatherLoop != null)
                {
                    _weatherLoop.Stop();
                }

                return;
            }

            if (library == null || !library.TryPick(desired.Value, out AudioClip clip, out float volume, out _))
            {
                if (_weatherLoop != null)
                {
                    _weatherLoop.Stop();
                }

                return;
            }

            if (_weatherLoop == null)
            {
                _weatherLoop = gameObject.AddComponent<AudioSource>();
                _weatherLoop.playOnAwake = false;
                _weatherLoop.loop = true;
                _weatherLoop.spatialBlend = 0f;
            }

            _weatherLoop.clip = clip;
            _weatherLoop.volume = volume;
            _weatherLoop.Play();
            Played?.Invoke(desired.Value, transform.position);
        }

        private Fighter Hook(MeleeCombatant combatant)
        {
            Transform body = combatant.transform;
            var fighter = new Fighter { LastStep = body.position, Health = combatant.GetComponent<Health>() };
            fighter.Swing = _ => Play(SoundId.Whoosh, body.position + Vector3.up * 1.3f);
            fighter.Thrust = () => Play(SoundId.Whoosh, body.position + Vector3.up * 1.3f, 0.7f);
            fighter.Bash = () => Play(SoundId.Whoosh, body.position + Vector3.up * 1.2f, 0.5f);
            fighter.Kick = () => Play(SoundId.Whoosh, body.position + Vector3.up * 0.6f, 0.5f);
            fighter.Draw = () => Play(SoundId.BowDraw, body.position + Vector3.up * 1.4f);
            fighter.Shot = _ => Play(SoundId.BowRelease, body.position + Vector3.up * 1.4f);
            combatant.DrawStarted += fighter.Draw;
            combatant.ShotFired += fighter.Shot;
            combatant.SwingStarted += fighter.Swing;
            combatant.ThrustStarted += fighter.Thrust;
            combatant.BashStarted += fighter.Bash;
            combatant.KickStarted += fighter.Kick;
            if (fighter.Health != null)
            {
                fighter.Damaged = (health, hit) =>
                {
                    if (!health.IsDead) // a killing blow cries out once, as a death
                    {
                        Play(SoundId.Pain, health.transform.position + Vector3.up * 1.5f);
                    }
                };
                fighter.Died = (health, hit) => Play(SoundId.Death, health.transform.position + Vector3.up * 1.2f);
                fighter.Health.Damaged += fighter.Damaged;
                fighter.Health.Died += fighter.Died;
            }

            return fighter;
        }

        private static void Unhook(MeleeCombatant combatant, Fighter fighter)
        {
            // A destroyed fighter's events died with it; only live ones need unhooking.
            if (combatant != null)
            {
                combatant.DrawStarted -= fighter.Draw;
                combatant.ShotFired -= fighter.Shot;
                combatant.SwingStarted -= fighter.Swing;
                combatant.ThrustStarted -= fighter.Thrust;
                combatant.BashStarted -= fighter.Bash;
                combatant.KickStarted -= fighter.Kick;
            }

            if (fighter.Health != null)
            {
                fighter.Health.Damaged -= fighter.Damaged;
                fighter.Health.Died -= fighter.Died;
            }
        }

        private void StartCrowd()
        {
            if (library == null || !library.TryPick(SoundId.CrowdLoop, out AudioClip clip, out float volume, out _))
            {
                return;
            }

            if (_crowd == null)
            {
                _crowd = gameObject.AddComponent<AudioSource>();
                _crowd.playOnAwake = false;
                _crowd.loop = true;
                _crowd.spatialBlend = 0f;
            }

            _crowd.clip = clip;
            _crowd.volume = volume;
            _crowd.Play();
            Played?.Invoke(SoundId.CrowdLoop, transform.position);
        }

        private void Footsteps()
        {
            foreach (KeyValuePair<MeleeCombatant, Fighter> pair in _fighters)
            {
                if (pair.Key == null)
                {
                    continue;
                }

                Vector3 position = pair.Key.transform.position;
                Vector3 moved = position - pair.Value.LastStep;
                moved.y = 0f;
                if (moved.magnitude < stride)
                {
                    continue;
                }

                pair.Value.LastStep = position;
                if (moved.magnitude > TeleportDistance)
                {
                    continue; // placed, not walking
                }

                if (Ground(position, out SurfaceKind surface))
                {
                    Play(surface == SurfaceKind.Dirt ? SoundId.StepSand : SoundId.StepStone, position);
                }
            }
        }

        /// <summary>The surface under <paramref name="feet"/>, ignoring fighters' own colliders.</summary>
        private static bool Ground(Vector3 feet, out SurfaceKind surface)
        {
            surface = SurfaceKind.Stone;
            RaycastHit[] hits = Physics.RaycastAll(feet + Vector3.up * 0.5f, Vector3.down, GroundRay, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Collider ground = null;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.GetComponentInParent<MeleeCombatant>() != null || hit.collider.GetComponent<HitZone>() != null)
                {
                    continue;
                }

                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    ground = hit.collider;
                }
            }

            if (ground == null)
            {
                return false; // in the air
            }

            surface = Surface.Of(ground);
            return true;
        }

        // ------------------------------------------------------------------ voices

        private void Stop(Kind kind)
        {
            foreach (Voice voice in _voices)
            {
                if (voice.Kind == kind && voice.Source.isPlaying)
                {
                    voice.Source.Stop();
                }
            }
        }

        private Voice FreeVoice(Kind kind)
        {
            int playing = 0;
            Voice idle = null;
            foreach (Voice voice in _voices)
            {
                if (voice.Source.isPlaying)
                {
                    if (voice.Kind == kind)
                    {
                        playing++;
                    }
                }
                else if (idle == null)
                {
                    idle = voice;
                }
            }

            if (playing >= MaxVoices[kind])
            {
                return null;
            }

            if (idle == null && _voices.Count < PoolSize)
            {
                var go = new GameObject($"Voice {_voices.Count}");
                go.transform.SetParent(transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 1.5f;
                source.maxDistance = audibleDistance;
                source.dopplerLevel = 0f;
                idle = new Voice { Source = source };
                _voices.Add(idle);
            }

            return idle;
        }
    }
}
