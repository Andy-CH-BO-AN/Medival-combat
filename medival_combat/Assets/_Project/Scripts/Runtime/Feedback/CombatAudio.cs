using System;
using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// Plays the fight's sounds from a <see cref="SoundLibrary"/>: blows by what they strike, blocks,
    /// parries and clashes, swings, cries of pain and death, footsteps by the ground underfoot, hooves
    /// and paws as they come down, the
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

        /// <summary>As many as all kinds together may play (<see cref="MaxVoices"/>); Unity itself mutes the faintest beyond 32.</summary>
        private const int PoolSize = 40;
        private const float RefreshSeconds = 1f;
        private const float GroundRay = 1.5f;
        /// <summary>A mount goes down this long after the blow that killed it (s).</summary>
        private const float MountFallsAfter = 0.65f;
        /// <summary>Hits at or above this damage make the crowd roar.</summary>
        private const float BigHitDamage = 40f;
        /// <summary>A fighter moved further than this in one frame was placed (spawn, respawn), not walking.</summary>
        private const float TeleportDistance = 3f;

        /// <summary>A gong or a horn is heard over the whole field, yet from its side of it.</summary>
        private const float SignalSpatial = 0.4f;

        private enum Kind { Impact, Block, Whoosh, Cry, Step, Cheer, Result, Hoof, Breath, Signal, Shout, Mob }

        private static readonly Dictionary<Kind, int> MaxVoices = new Dictionary<Kind, int>
        {
            { Kind.Impact, 6 }, { Kind.Block, 4 }, { Kind.Whoosh, 4 }, { Kind.Cry, 3 }, { Kind.Step, 4 }, { Kind.Cheer, 1 }, { Kind.Result, 1 }, { Kind.Hoof, 8 },
            { Kind.Breath, 2 }, { Kind.Signal, 4 }, { Kind.Shout, 5 }, { Kind.Mob, 2 },
        };

        private sealed class Voice
        {
            public AudioSource Source;
            public Kind Kind;
            /// <summary>One of the player's own: the last to be cut short.</summary>
            public bool Matters;
            /// <summary>How near the crowd is that makes it, as a share of its loudness at hand, and how loud it is there. Null: it is no crowd.</summary>
            public Func<float> Near;
            public float Loud;
        }

        private sealed class Fighter
        {
            public Vector3 LastStep;
            public Stamina Stamina;
            public bool IsPlayer;
            public float NextBreath;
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

        private sealed class Animal
        {
            public Health Health;
            public Action<Health, HitInfo> Damaged;
            public Action<Health, HitInfo> Died;
        }

        private readonly List<Voice> _voices = new List<Voice>();
        private readonly Dictionary<MeleeCombatant, Fighter> _fighters = new Dictionary<MeleeCombatant, Fighter>();
        private readonly List<MeleeCombatant> _gone = new List<MeleeCombatant>();
        private readonly Dictionary<Mount, Animal> _mounts = new Dictionary<Mount, Animal>();
        private readonly List<Mount> _goneMounts = new List<Mount>();
        private AudioSource _crowd;
        private float _crowdLoud;
        private Colosseum _arena;
        /// <summary>The public in the stands is as loud as it gets inside the building, and is not heard any more so far outside it (m).</summary>
        private const float StandsSilentAt = 160f;
        /// <summary>A crowd in the open is as loud as it gets this near, and is not heard any more from this far (m).</summary>
        private const float CrowdAtHand = 12f, CrowdSilentAt = 120f;
        /// <summary>Fainter than this it need not begin.</summary>
        private const float Inaudible = 0.01f;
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
            MeleeCombatant.ShieldWorn += OnShieldWorn;
            MeleeCombatant.BladeDrawn += OnBladeDrawn;
            MountSteps.Any += OnMountStep;
            GamePause.Changed += OnPauseChanged;
            WeatherController.AnyWeatherApplied += OnWeatherApplied;
            _nextRefresh = 0f;
        }

        private void OnDisable()
        {
            MeleeCombatant.AnyHitLanded -= OnHitLanded;
            MeleeCombatant.AnyContact -= OnContact;
            MeleeCombatant.ShieldWorn -= OnShieldWorn;
            MeleeCombatant.BladeDrawn -= OnBladeDrawn;
            MountSteps.Any -= OnMountStep;
            GamePause.Changed -= OnPauseChanged;
            WeatherController.AnyWeatherApplied -= OnWeatherApplied;
            AudioListener.pause = false;
            foreach (KeyValuePair<MeleeCombatant, Fighter> pair in _fighters)
            {
                Unhook(pair.Key, pair.Value);
            }

            _fighters.Clear();
            foreach (KeyValuePair<Mount, Animal> pair in _mounts)
            {
                Unhook(pair.Value);
            }

            _mounts.Clear();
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
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Marks);
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + RefreshSeconds;
                Refresh();
            }
            else if (MeleeCombatant.All.Count != _known)
            {
                MeetFighters(); // somebody has just stepped into a fight, and may be struck at once
            }

            Footsteps();
            Breaths();
            CrowdsFade();
        }

        /// <summary>The further he gets from a crowd the less he hears of it, while it shouts too.</summary>
        private void CrowdsFade()
        {
            if (_crowd != null)
            {
                _crowd.volume = _crowdLoud * StandsNear();
            }

            foreach (Voice voice in _voices)
            {
                if (voice.Near != null && voice.Source.isPlaying)
                {
                    voice.Source.volume = voice.Loud * voice.Near();
                }
            }
        }

        /// <summary>What is left of a crowd's noise at this distance (m): all of it at hand, less and less further off, and in the end nothing.</summary>
        private static float Left(float metres, float atHand, float silentAt)
        {
            float left = 1f - Mathf.InverseLerp(atHand, silentAt, metres);
            return left * left;
        }

        private static Vector3? Ear => Camera.main != null ? Camera.main.transform.position : (Vector3?)null;

        /// <summary>So far outside the building of the arena (m); inside it less than nothing.</summary>
        private float OutsideTheArena(Vector3 at)
        {
            Vector3 here = _arena.transform.InverseTransformPoint(at);
            RomanCityLayout.Locate(here.x, here.z, out _, out float far);
            return far - ColosseumLayout.OuterD;
        }

        private float StandsNear() => _arena == null || Ear is not Vector3 ear ? 1f : Left(OutsideTheArena(ear), 0f, StandsSilentAt);

        /// <summary>People who stand along this line shout, heard from wherever along it they are nearest to him. False: he is too far off, or there is no clip.</summary>
        public bool PlayCrowd(Vector3 from, Vector3 to, float loud)
        {
            Vector3 middle = (from + to) * 0.5f;
            return PlayCrowd(middle, loud, () =>
            {
                if (Ear is not Vector3 ear)
                {
                    return 1f;
                }

                Vector3 along = to - from;
                float share = along.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector3.Dot(ear - from, along) / along.sqrMagnitude) : 0f;
                return Left(Vector3.Distance(ear, from + along * share), CrowdAtHand, CrowdSilentAt);
            });
        }

        /// <summary>The public in the stands.</summary>
        private bool StandsCheer(float loud) => PlayCrowd(transform.position, loud, StandsNear);

        private bool PlayCrowd(Vector3 at, float loud, Func<float> near)
        {
            float now = near();
            if (now < Inaudible || !Play(SoundId.CrowdCheer, at, loud))
            {
                return false;
            }

            _latest.Near = near;
            _latest.Loud = _latest.Source.volume;
            _latest.Source.volume = _latest.Loud * now;
            return true;
        }

        /// <summary>The voice that began last.</summary>
        private Voice _latest;

        /// <summary>Plays <paramref name="id"/> at <paramref name="position"/>; false when it has no clip, its kind is at its cap or it is too far off to be heard.</summary>
        public bool Play(SoundId id, Vector3 position) => Play(id, position, 1f);

        /// <summary>
        /// Also scaled in loudness and pitch. A sound that <paramref name="matters"/> (the player's own
        /// block, step, swing or cry) takes the place of the farthest of its kind when all its voices are busy.
        /// </summary>
        public bool Play(SoundId id, Vector3 position, float volumeScale, float pitchScale = 1f, bool matters = false)
        {
            Kind kind = KindOf(id);
            if (library == null || (!matters && FadesAway(kind) && !IsHeard(position)))
            {
                return false;
            }

            if (!library.TryPick(id, out AudioClip clip, out float volume, out float spread)
                && !(id == SoundId.HitStraw && library.TryPick(SoundId.HitWood, out clip, out volume, out spread)))
            {
                return false; // straw falls back to wood until it has a clip of its own
            }

            Voice voice = FreeVoice(kind) ?? (matters ? FarthestVoice(kind) : null);
            if (voice == null)
            {
                return false;
            }

            AudioSource source = voice.Source;
            voice.Kind = kind;
            voice.Near = null;
            _latest = voice;
            voice.Matters = matters;
            // His own breath goes where he goes.
            bool positional = kind != Kind.Cheer && kind != Kind.Result && !(kind == Kind.Breath && matters);
            source.transform.position = position;
            source.spatialBlend = !positional ? 0f : kind == Kind.Signal ? SignalSpatial : 1f;
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume * volumeScale);
            source.pitch = pitchScale * (1f + UnityEngine.Random.Range(-spread, spread));
            source.Play();
            Played?.Invoke(id, position);
            return true;
        }

        /// <summary>Plays <paramref name="id"/> all the way through, even when the scene changes under it.</summary>
        public void PlayThrough(SoundId id, Vector3 position)
        {
            if (library == null || !library.TryPick(id, out AudioClip clip, out float volume, out _))
            {
                return;
            }

            var go = new GameObject(id.ToString());
            DontDestroyOnLoad(go);
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = volume;
            source.spatialBlend = SignalSpatial;
            source.dopplerLevel = 0f; // he may be walking as it rings
            source.maxDistance = audibleDistance;
            source.minDistance = 1.5f;
            source.Play();
            Destroy(go, clip.length + 0.1f);
            Played?.Invoke(id, position);
        }

        // ------------------------------------------------------------------ triggers

        private void OnHitLanded(MeleeCombatant attacker, HitInfo hit, HitZone zone)
        {
            SurfaceKind surface = hit.SurfaceOn(zone);
            bool blunt = hit.Kind == AttackKind.Kick || hit.Kind == AttackKind.Bash || hit.Kind == AttackKind.Trample || hit.ShaftHit;
            SoundId id = blunt ? SoundId.Thud
                : hit.Kind == AttackKind.Shot && surface != SurfaceKind.Flesh && surface != SurfaceKind.Metal ? SoundId.ArrowHit
                : ImpactFor(surface);
            Play(id, hit.Point);
            // Health has taken the blow before this event, so a kill reads as dead here.
            bool killed = zone != null && zone.Owner != null && zone.Owner.IsDead;
            if ((zone == null || zone.Surface == SurfaceKind.Flesh) && (killed || hit.Damage >= BigHitDamage) && _crowd != null
                && (_arena == null || OutsideTheArena(hit.Point) < 0f)) // what happens outside they do not see
            {
                StandsCheer(0.8f);
            }
        }

        private void OnMountStep(MountSteps.Step step)
        {
            if (!IsHeard(step.Point) || !Ground(step.Point, out SurfaceKind surface))
            {
                return;
            }

            SoundId id = step.Mount.Definition.Paws ? SoundId.PawStep : surface == SurfaceKind.Dirt ? SoundId.HoofDirt : SoundId.HoofStone;
            Play(id, step.Point, Mathf.Lerp(0.45f, 1f, step.Speed / 9f)); // sets its feet down softly at a walk
        }

        private System.Collections.IEnumerator FallsDown(Mount mount)
        {
            yield return new WaitForSeconds(MountFallsAfter);
            if (mount != null)
            {
                Play(SoundId.MountFall, mount.transform.position);
            }
        }

        private void OnContact(CombatContact contact)
        {
            bool his = contact.Type != ContactType.Environment && (IsPlayer(contact.Attacker) || IsPlayer(contact.Defender));
            if (contact.ByArrow && contact.Surface != SurfaceKind.Stone && contact.Surface != SurfaceKind.Metal)
            {
                if (contact.Type == ContactType.GuardBroken)
                {
                    Play(SoundId.GuardBreak, contact.Point, 1f, 1f, his);
                }

                Play(SoundId.ArrowHit, contact.Point, 1f, 1f, his);
                return;
            }

            switch (contact.Type)
            {
                case ContactType.Parried:
                    // Steel on steel rings; a parry on a wooden shield knocks like any blow on wood.
                    Play(contact.Surface == SurfaceKind.Metal ? SoundId.Parry : ImpactFor(contact.Surface), contact.Point, 1f, 1f, his);
                    break;
                case ContactType.GuardBroken when Play(SoundId.GuardBreak, contact.Point, 1f, 1f, his):
                    break; // with no clip of its own it sounds like a block
                case ContactType.Blocked:
                case ContactType.GuardBroken:
                    Play(contact.Surface == SurfaceKind.Metal ? SoundId.Block : ImpactFor(contact.Surface), contact.Point, 1f, 1f, his);
                    break;
                case ContactType.Clash:
                    Play(SoundId.Block, contact.Point, 1f, 1f, his);
                    break;
                case ContactType.Environment:
                    Play(ImpactFor(contact.Surface), contact.Point);
                    break;
            }
        }

        /// <summary>A shield cracks when little of it is left, and breaks with a crash.</summary>
        private void OnShieldWorn(MeleeCombatant bearer, float before, float now)
        {
            bool iron = bearer.ShieldSurface == SurfaceKind.Metal;
            if (now <= 0f)
            {
                Play(iron ? SoundId.HitMetal : SoundId.WoodCrash, bearer.ShieldRig.position, iron ? 1f : 0.55f, iron ? 0.5f : 1.35f, IsPlayer(bearer));
            }
            else if (before > ShieldRules.Cracked && now <= ShieldRules.Cracked)
            {
                Play(iron ? SoundId.HitMetal : SoundId.HitWood, bearer.ShieldRig.position, 1f, 0.6f, IsPlayer(bearer));
            }
        }

        private bool IsPlayer(MeleeCombatant combatant) =>
            combatant != null && _fighters.TryGetValue(combatant, out Fighter fighter) && fighter.IsPlayer;

        /// <summary>The pause menu silences every sound, the crowd included, until play resumes.</summary>
        private static void OnPauseChanged(bool paused) => AudioListener.pause = paused;

        private void OnDuelDecided(bool playerWon)
        {
            Play(playerWon ? SoundId.Victory : SoundId.Defeat, transform.position);
            if (_crowd != null)
            {
                // The end of the duel gets the full roar, even over a cheer for an earlier blow.
                Stop(Kind.Cheer);
                StandsCheer(1f);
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
                case SoundId.GuardBreak:
                    return Kind.Block;
                case SoundId.Breath:
                    return Kind.Breath;
                case SoundId.Gong:
                case SoundId.Horn:
                case SoundId.AlarmBell:
                case SoundId.RamBlow:
                case SoundId.WoodCrash:
                    return Kind.Signal;
                case SoundId.Shout:
                    return Kind.Shout;
                case SoundId.MobRoar:
                    return Kind.Mob;
                case SoundId.Whoosh:
                case SoundId.SwordDraw:
                    return Kind.Whoosh;
                case SoundId.Pain:
                case SoundId.Death:
                case SoundId.Snort:
                case SoundId.Hiss:
                    return Kind.Cry;
                case SoundId.StepSand:
                case SoundId.StepStone:
                    return Kind.Step;
                case SoundId.HoofDirt:
                case SoundId.HoofStone:
                case SoundId.PawStep:
                    return Kind.Hoof;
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

        private int _known; // fighters about when last looked

        private void MeetFighters()
        {
            _known = MeleeCombatant.All.Count;
            for (int i = 0; i < _known; i++)
            {
                MeleeCombatant combatant = MeleeCombatant.All[i];
                if (!_fighters.ContainsKey(combatant))
                {
                    _fighters.Add(combatant, Hook(combatant));
                }
            }
        }

        private void OnBladeDrawn(MeleeCombatant fighter) => Play(SoundId.SwordDraw, fighter.transform.position + Vector3.up);

        /// <summary>Picks up new fighters, the duel and the colosseum; drops destroyed fighters.</summary>
        private void Refresh()
        {
            MeetFighters();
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

            foreach (Mount mount in Mount.All)
            {
                if (!_mounts.ContainsKey(mount))
                {
                    _mounts.Add(mount, Hook(mount));
                }
            }

            _goneMounts.Clear();
            foreach (KeyValuePair<Mount, Animal> pair in _mounts)
            {
                if (pair.Key == null)
                {
                    _goneMounts.Add(pair.Key);
                }
            }

            foreach (Mount gone in _goneMounts)
            {
                _mounts.Remove(gone);
            }

            if (_match == null)
            {
                _match = FindAnyObjectByType<DuelMatch>();
                if (_match != null)
                {
                    _match.Decided += OnDuelDecided;
                }
            }

            _arena = FindAnyObjectByType<Colosseum>();
            bool inColosseum = _arena != null && _arena.HasPublic;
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
            var fighter = new Fighter
            {
                LastStep = body.position,
                Health = combatant.GetComponent<Health>(),
                Stamina = combatant.GetComponent<Stamina>(),
                IsPlayer = combatant.GetComponent<PlayerCombatInput>() != null,
            };
            void Sound(SoundId id, float height, float volume = 1f) => Play(id, body.position + Vector3.up * height, volume, 1f, fighter.IsPlayer);
            fighter.Swing = _ => Sound(SoundId.Whoosh, 1.3f);
            fighter.Thrust = () => Sound(SoundId.Whoosh, 1.3f, 0.7f);
            fighter.Bash = () => Sound(SoundId.Whoosh, 1.2f, 0.5f);
            fighter.Kick = () => Sound(SoundId.Whoosh, 0.6f, 0.5f);
            fighter.Draw = () => Sound(SoundId.BowDraw, 1.4f);
            fighter.Shot = _ => Sound(SoundId.BowRelease, 1.4f);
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
                        Sound(SoundId.Pain, 1.5f);
                    }
                };
                fighter.Died = (health, hit) => Sound(SoundId.Death, 1.2f);
                fighter.Health.Damaged += fighter.Damaged;
                fighter.Health.Died += fighter.Died;
            }

            return fighter;
        }

        private Animal Hook(Mount mount)
        {
            SoundId cry = mount.Definition.Hisses ? SoundId.Hiss : SoundId.Snort;
            var animal = new Animal { Health = mount.Health };
            animal.Damaged = (health, _) =>
            {
                if (!health.IsDead)
                {
                    Play(cry, health.transform.position + Vector3.up * 1.4f);
                }
            };
            animal.Died = (health, _) =>
            {
                Play(cry, health.transform.position + Vector3.up * 1.2f);
                StartCoroutine(FallsDown(mount));
            };
            animal.Health.Damaged += animal.Damaged;
            animal.Health.Died += animal.Died;
            return animal;
        }

        private static void Unhook(Animal animal)
        {
            if (animal.Health != null)
            {
                animal.Health.Damaged -= animal.Damaged;
                animal.Health.Died -= animal.Died;
            }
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
            _crowdLoud = volume;
            _crowd.volume = volume * StandsNear();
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
                bool climbs = pair.Key.OnLadder != null;
                moved.y = climbs ? moved.y : 0f;
                if (moved.magnitude < (climbs ? Climbing.Ladder.Gap : stride))
                {
                    continue;
                }

                pair.Value.LastStep = position;
                if (moved.magnitude > TeleportDistance || pair.Key.Ride != null)
                {
                    continue; // placed or carried, not walking
                }

                if (climbs)
                {
                    Play(SoundId.StepStone, position, 1f, 1f, pair.Value.IsPlayer); // a hand or a foot on the next rung
                    continue;
                }

                if ((pair.Value.IsPlayer || IsHeard(position)) && Ground(position, out SurfaceKind surface))
                {
                    Play(surface == SurfaceKind.Dirt ? SoundId.StepSand : SoundId.StepStone, position, 1f, 1f, pair.Value.IsPlayer);
                }
            }
        }

        /// <summary>
        /// A tired or badly hurt man is heard to breathe, faster and harder the less he has left: the
        /// player always, others only within arm's reach of the ear.
        /// </summary>
        private void Breaths()
        {
            Camera ear = Camera.main;
            if (ear == null)
            {
                return;
            }

            Vector3 at = ear.transform.position;
            foreach (KeyValuePair<MeleeCombatant, Fighter> pair in _fighters)
            {
                Fighter fighter = pair.Value;
                if (Time.time < fighter.NextBreath || pair.Key == null)
                {
                    continue;
                }

                Vector3 mouth = pair.Key.ViewAnchor != null ? pair.Key.ViewAnchor.position : pair.Key.transform.position + Vector3.up * 1.5f;
                float effort = Effort(fighter.Stamina, fighter.Health);
                if (effort <= 0f || (!fighter.IsPlayer && (mouth - at).sqrMagnitude > CueTuning.BreathWithin * CueTuning.BreathWithin))
                {
                    fighter.NextBreath = Time.time + 0.25f; // look again soon, not every frame
                    continue;
                }

                bool heard = Play(SoundId.Breath, mouth, Mathf.Lerp(CueTuning.BreathSoft, CueTuning.BreathLoud, effort), 1f, fighter.IsPlayer);
                fighter.NextBreath = Time.time + (heard ? Mathf.Lerp(CueTuning.BreathSlow, CueTuning.BreathFast, effort) : 0.25f);
            }
        }

        /// <summary>How hard somebody breathes. 0: easily, or no more at all; 1: nothing left, or all but dead.</summary>
        public static float Effort(Stamina stamina, Health health)
        {
            if (health != null && health.IsDead)
            {
                return 0f;
            }

            float left = 1f;
            if (stamina != null && stamina.Max > 0f)
            {
                left = stamina.Current / stamina.Max;
            }

            if (health != null && health.Max > 0f)
            {
                left = Mathf.Min(left, health.Current / health.Max);
            }

            return Mathf.Clamp01(1f - left / CueTuning.BreathFrom);
        }

        /// <summary>
        /// The noise of a fight, which is all but gone at <see cref="audibleDistance"/>. With a thousand
        /// at it over a whole town, such blows would hold every voice there is, and those beside him have none.
        /// </summary>
        private static bool FadesAway(Kind kind) =>
            kind is Kind.Impact or Kind.Block or Kind.Whoosh or Kind.Cry or Kind.Step or Kind.Hoof;

        /// <summary>Near enough to be heard. For a step it is asked before the ground is looked at: a cavalry has thousands of hoofs.</summary>
        private bool IsHeard(Vector3 at)
        {
            Camera ear = Camera.main;
            return ear == null || (ear.transform.position - at).sqrMagnitude < audibleDistance * audibleDistance;
        }

        /// <summary>The surface under <paramref name="feet"/>, ignoring fighters' own colliders.</summary>
        private static bool Ground(Vector3 feet, out SurfaceKind surface)
        {
            surface = SurfaceKind.Stone;
            if (!MountGround.Underfoot(feet + Vector3.up * 0.5f, GroundRay, out RaycastHit hit))
            {
                return false; // in the air
            }

            surface = Surface.Of(hit.collider);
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

        /// <summary>The voice of this kind farthest from the ear, the player's own last, cut short to be used again; null when none plays.</summary>
        private Voice FarthestVoice(Kind kind)
        {
            Vector3 ear = Camera.main != null ? Camera.main.transform.position : transform.position;
            Voice farthest = null;
            float distance = -1f;
            foreach (Voice voice in _voices)
            {
                float away = voice.Matters ? 0f : 1f + (voice.Source.transform.position - ear).sqrMagnitude;
                if (voice.Kind == kind && voice.Source.isPlaying && away > distance)
                {
                    distance = away;
                    farthest = voice;
                }
            }

            farthest?.Source.Stop();
            return farthest;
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
