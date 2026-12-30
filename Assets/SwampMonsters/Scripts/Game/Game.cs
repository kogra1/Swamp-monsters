using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace SwampMonsters
{
    /// <summary>
    /// Runs the show. Put this on one object in an empty scene and press play: it builds the swamp, the player and the
    /// interface, then deals out waves until somebody loses.
    /// </summary>
    [DefaultExecutionOrder(-10)]    // after the player has read the controls, before the weapons use them up
    public sealed class Game : MonoBehaviour
    {
        public enum Phase { Title, Arriving, Fight, Cleared, Choose, Dead }

        public static Game Current { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Current = null; Remembers = true; }

        [Tooltip("The shape of the first swamp. 0 picks one at random. Every new run after that gets a new one.")]
        public int Seed = 11;
        [Tooltip("Skip the title screen.")]
        public bool StartAtOnce;

        public Phase Now { get; private set; }
        /// <summary>When the current phase began, in real seconds.</summary>
        public float Since { get; private set; }
        public bool Paused { get; private set; }
        public Player Me { get; private set; }
        public Wave Wave { get; private set; }
        public int WaveNumber { get; private set; }
        public Score Score { get; private set; } = new();
        public readonly List<Idol> Idols = new();
        public Menu Menu { get; private set; }
        public Hud Hud { get; private set; }
        public string Killer { get; private set; } = "";
        /// <summary>Where this run is, or the last one was.</summary>
        public Level Level { get; private set; }
        /// <summary>The best so far in the place this is about.</summary>
        public int Best { get => best[(int)Level]; private set => best[(int)Level] = value; }
        public int BestWave { get => bestWave[(int)Level]; private set => bestWave[(int)Level] = value; }
        public (int points, int wave) Record(Level where) => (best[(int)where], bestWave[(int)where]);
        /// <summary>Whether the last run ended between somebody's teeth.</summary>
        public bool Eaten { get; private set; }
        public int Remaining => (Wave != null ? Wave.Queue.Count : 0) + Creature.All.Count;

        /// <summary>Whether scores and settings are kept from one session to the next. Tests turn this off.</summary>
        public static bool Remembers = true;
        static int Recall(string key, int or) => Remembers ? PlayerPrefs.GetInt(key, or) : or;
        static float Recall(string key, float or) => Remembers ? PlayerPrefs.GetFloat(key, or) : or;
        static void Keep(string key, float value) { if (Remembers) PlayerPrefs.SetFloat(key, value); }

        static string Key(string what, Level where) => "SwampMonsters." + what + (where == Level.Swamp ? "" : where.ToString());
        const string LookKey = "SwampMonsters.Look", SoundKey = "SwampMonsters.Sound", MusicKey = "SwampMonsters.Music", ShakeKey = "SwampMonsters.Shake";

        System.Random rng;
        Atmosphere air;
        Sheet sheet;
        Canvas canvas;
        float nextSpawn, phaseAt, look;
        readonly Dictionary<Charm, int> taken = new();
        Lure lure;
        readonly int[] best = new int[2], bestWave = new int[2];
        readonly HashSet<Level> seen = new();
        /// <summary>Whether somebody has already had a run in the place that stands now.</summary>
        bool used;
        Vector3 oldGravity;
        float oldStep, oldMost;

        /// <summary>Something for monsters to follow about behind the title.</summary>
        sealed class Lure : IPrey
        {
            public Vector3 Position => new(Mathf.Cos(Time.time * .13f) * 9f, 1.2f, Mathf.Sin(Time.time * .13f) * 9f);
            public Vector3 Velocity => Vector3.zero;
            public bool Alive => true;
            public void Hurt(float damage, Vector3 push, string by) { }
        }

        // ---- setting up ----

        void Awake()
        {
            if (Current && Current != this) { Destroy(gameObject); return; }
            Current = this;
            (oldGravity, oldStep, oldMost) = (Physics.gravity, Time.fixedDeltaTime, Time.maximumDeltaTime);
            Physics.gravity = Vector3.down * 16f;
            Time.fixedDeltaTime = 1f / 60f;
            Time.maximumDeltaTime = .05f;
            Layers.Configure();

            foreach (Level l in System.Enum.GetValues(typeof(Level))) { best[(int)l] = Recall(Key("Best", l), 0); bestWave[(int)l] = Recall(Key("BestWave", l), 0); }
            look = Recall(LookKey, .35f);
            Sfx.Volume = Recall(SoundKey, .8f);
            Music.Volume = Recall(MusicKey, .55f);
            Feel.Shakiness = Recall(ShakeKey, .7f);

            if (Seed == 0) Seed = Random.Range(1, 99999);
            Feel.Ensure();
            Sfx.Warm();
            new GameObject("Music").AddComponent<Music>();
            air = new GameObject("Atmosphere").AddComponent<Atmosphere>();
            Hud = new Hud(this);
            sheet = Sheet.Create(out canvas);
            sheet.Draw = Hud.Draw;
            Creature.Died += Tally;
            Tricks.Called += Trick;
            GoTo(Level.Swamp);
            if (StartAtOnce) Begin(); else ShowTitle();
        }

        void OnDestroy()
        {
            if (Current != this) return;
            Current = null;
            Creature.Died -= Tally;
            Tricks.Called -= Trick;
            (Physics.gravity, Time.fixedDeltaTime, Time.maximumDeltaTime) = (oldGravity, oldStep, oldMost);
            Layers.Restore();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (canvas) Destroy(canvas.gameObject);
        }

        void Enter(Phase p) { Now = p; Since = Real.Time; phaseAt = Time.time; }

        /// <summary>Everything from the last run goes, whatever state it was left in.</summary>
        void Sweep()
        {
            Feel.Paused = false; Feel.Focus = 1f; Feel.Calm();
            Paused = false;
            for (int i = Wire.All.Count - 1; i >= 0; i--) Destroy(Wire.All[i].gameObject);
            Wire.All.Clear();
            foreach (var c in Creature.All.ToArray()) Destroy(c.gameObject);
            Creature.All.Clear();
            foreach (var i in Idols) if (i) Destroy(i.gameObject);
            Idols.Clear();
            foreach (var g in FindObjectsByType<Gland>(FindObjectsSortMode.None)) Destroy(g.gameObject);
            foreach (var b in FindObjectsByType<Bang>(FindObjectsSortMode.None)) Destroy(b.gameObject);
            Scraps.Clear();
            Fx.Clear();
            Hud.Clear();
            if (Me) { DestroyImmediate(Me.gameObject); Me = null; }
            Perks.Reset();
            taken.Clear();
            Wave = null;
            WaveNumber = 0;
            Score = new Score();
        }

        /// <summary>Makes sure of a place like that nobody has had a run in yet.</summary>
        void GoTo(Level where)
        {
            Level = Music.Where = where;
            var world = SwampWorld.Current;
            if (world && world.Level == where && !used) return;
            if (world) DestroyImmediate(world.gameObject);
            if (!seen.Add(where)) Seed = Random.Range(1, 99999);
            rng = new System.Random(Seed);
            SwampWorld.Build(Seed, where);
            used = false;
        }

        void Arrive()
        {
            var (at, yaw) = SwampWorld.Current.Start;
            Me = Player.Create(at, yaw);
            Me.Arsenal.First = Level == Level.Titans ? 1 : 0;      // against giants it takes a blade
            Me.Sensitivity = Mathf.Lerp(.02f, .2f, look);
        }

        void ShowTitle()
        {
            Sweep();
            bool first = seen.Count == 1 && !used;
            GoTo(Level.Swamp);
            Arrive();
            Me.Active = false;
            Me.Arsenal.Hide(true);
            Prey.Current = lure = new Lure();
            air.Set(Mood.Dusk, first ? 0f : 2f);
            Music.Heat = 0;
            Creature.Spawn<Stilt>(SwampWorld.Current.Room(new Vector3(9, 0, 7)), 200);
            for (int i = 0; i < 4; i++) Creature.Spawn<Tick>(SwampWorld.Current.Room(new Vector3(6 + i * 1.3f, 0, 9 - i)), i * 80);
            Enter(Phase.Title);
            Menu = new Menu { At = new Vector2(130, 490) }.Add("PLAY", () => Begin(Level.Swamp), "MONSTERS IN A SWAMP").Add("TITAN MODE", () => Begin(Level.Titans), "GIANTS IN A DROWNED TOWN");
            Options(Menu).Add("QUIT", Quit);
        }

        Menu Options(Menu m) => m
            .Add("LOOK SPEED", () => look, v => { look = v; Keep(LookKey, v); if (Me) Me.Sensitivity = Mathf.Lerp(.02f, .2f, v); })
            .Add("SOUND", () => Sfx.Volume, v => { Sfx.Volume = v; Keep(SoundKey, v); })
            .Add("MUSIC", () => Music.Volume, v => { Music.Volume = v; Keep(MusicKey, v); })
            .Add("SHAKE", () => Feel.Shakiness, v => { Feel.Shakiness = v; Keep(ShakeKey, v); Feel.Shake(.5f); });

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Starts a new run in the same place as the last.</summary>
        public void Begin() => Begin(Level);

        /// <summary>Starts a new run.</summary>
        public void Begin(Level where)
        {
            Sweep();
            GoTo(where);
            Arrive();
            used = true;
            Me.Active = true;
            Me.Died += Lose;
            Menu = null;
            NextWave();
        }

        // ---- waves ----

        void NextWave()
        {
            WaveNumber++;
            Wave = Wave.Number(WaveNumber, rng, Level);
            air.Set(Wave.Mood, WaveNumber == 1 ? .5f : 5f);
            Music.Heat = Wave.Boss ? 2f : 1f;
            Hud.Banner(Wave.Title, Wave.Hint, 3.6f);
            Sfx.Play(Sound.Bell, Me.Position, 1f, Wave.Boss ? .5f : 1f);
            nextSpawn = Time.time + 2.2f;
            Enter(Phase.Arriving);
        }

        void SpawnNext()
        {
            var beast = Wave.Queue[0];
            Wave.Queue.RemoveAt(0);
            Waves.Arrive(beast, Me.Position, rng);
            nextSpawn = Time.time + Wave.Every * (Creature.All.Count < 3 ? .5f : 1f);
        }

        void Clear()
        {
            Enter(Phase.Cleared);
            Music.Heat = 0;
            Feel.Slow(.25f, .9f);
            Me.Heal(25);
            int bonus = 50 * WaveNumber;
            Score.Bonus(bonus);
            Hud.Call(!Wave.Boss ? "ALL QUIET" : Level == Level.Titans ? "THE TOWN IS YOURS" : "THE SWAMP IS YOURS", bonus);
            Remember();
        }

        void Offer()
        {
            Enter(Phase.Choose);
            // Around the fire, on the side the player is on, but never on top of them.
            var here = Me.Position.Flat();
            float side = Mathf.Atan2(here.x, here.z);
            if (here.magnitude is > 1.6f and < 5f) side += Mathf.PI;
            var hand = Charm.Draw(rng, taken, 3, Level);
            for (int i = 0; i < hand.Count; i++)
            {
                float a = side + (i - (hand.Count - 1) * .5f) * .72f;
                var p = new Vector3(Mathf.Sin(a) * 3.3f, 0, Mathf.Cos(a) * 3.3f);
                p.y = Terra.At(p);
                var idol = Idol.Raise(hand[i], p, a * Mathf.Rad2Deg);
                idol.Chosen += Choose;
                Idols.Add(idol);
            }
        }

        void Choose(Idol it)
        {
            it.Charm.Take(Me);
            taken[it.Charm] = taken.TryGetValue(it.Charm, out int n) ? n + 1 : 1;
            Hud.Banner(it.Charm.Name, it.Charm.Line, 2.4f);
            Sfx.Play(Sound.Heal, Me.Position, 1f, .8f);
            foreach (var other in Idols) if (other && other != it) other.Sink();
            Idols.Clear();
            Enter(Phase.Cleared);
            phaseAt = Time.time + 1.3f;
        }

        // ---- scoring ----

        void Trick(string name, int worth)
        {
            if (Now == Phase.Title) return;
            Hud.Call(name, worth * Score.Multiplier);
            Score.Trick(name, worth);
        }

        void Tally(Creature c, Source by)
        {
            if (Now is Phase.Title or Phase.Dead) return;
            Score.Kill(c.Worth);
            var at = c.Position;
            bool flung = Time.time - c.FlungAt < 5f, wired = Time.time - c.WiredAt < 2.5f;
            var giant = c as Titan;
            string trick = giant && giant.Ended != Titan.End.Other ? Felled(giant, by) : by switch
            {
                Source.Sulphur => wired ? "DRAGGED TO HELL" : flung ? "HOLE IN ONE" : "SULPHUR BATH",
                Source.Stake => "SKEWERED",
                Source.Blast => c is Bloat ? "CHAIN REACTION" : "KABOOM",
                Source.Wire => "CHEESE WIRE",
                Source.Impact => wired ? "WRECKING BALL" : flung && c.FlungBy == Source.Hammer ? "HOME RUN" : flung && c.FlungBy == Source.Impact ? "BOWLED OVER" : flung ? "PUNTED" : null,
                Source.Kick => "THE BOOT",
                _ => null,
            };
            if (trick != null) Tricks.Call(trick, c is Bloat ? 5 : 10 + c.Worth / 4);
            if (by == Source.Impact && Perks.Now.Volatile && c is not Bloat) Bang.After(.1f, at, 4.2f, 30f, 10f);
            if (Me && Me.Alive)
            {
                Me.Arsenal.Sword.Meter = Mathf.Min(1f, Me.Arsenal.Sword.Meter + (giant ? .4f : .12f));
                if (giant && giant.Ended == Titan.End.Nape && Perks.Now.SecondWind > 0) { Me.Heal(Perks.Now.SecondWind); Me.Gas.Fill(); Sfx.Play(Sound.Heal, Me.Position, .8f, 1.1f); }
                int glands = c.Worth >= 1000 ? 8 : giant ? c.Worth >= 100 ? 4 : 3 : c.Worth >= 40 ? 2 : Random.value < .3f ? 1 : 0;
                if (glands > 0 && by != Source.Sulphur) Gland.Drop(at, glands);
            }
        }

        /// <summary>How somebody went about it with a giant.</summary>
        string Felled(Titan it, Source by) => it.Ended switch
        {
            Titan.End.Head => "OFF WITH ITS HEAD",
            Titan.End.Chest => "HEARTBREAKER",
            Titan.End.Limbs => "BIT BY BIT",
            _ => by == Source.Hammer ? "CRICK IN THE NECK" : Me && !Me.Grounded && Me.Velocity.magnitude > 13f ? "FLY-BY" : "PAIN IN THE NECK",
        };

        void Lose(string by)
        {
            Killer = by;
            Eaten = Me.Holder;
            Music.Heat = 0;
            Remember();
            Enter(Phase.Dead);
            Menu = new Menu { At = new Vector2(130, 380) }.Add("AGAIN", Begin).Add("TITLE", ShowTitle);
        }

        void Remember()
        {
            Best = Mathf.Max(Best, Score.Points);
            BestWave = Mathf.Max(BestWave, WaveNumber);
            if (!Remembers) return;
            PlayerPrefs.SetInt(Key("Best", Level), Best);
            PlayerPrefs.SetInt(Key("BestWave", Level), BestWave);
            PlayerPrefs.Save();
        }

        // ---- every frame ----

        public void Pause(bool on)
        {
            if (on == Paused || (on && Now is Phase.Title or Phase.Dead)) return;
            Paused = Feel.Paused = on;
            if (Me) Me.Active = !on && Me.Alive;
            Menu = on ? Options(new Menu { At = new Vector2(130, 620) }.Add("BACK TO IT", () => Pause(false))).Add("START AGAIN", Begin).Add("TITLE", ShowTitle) : null;
        }

        void OnApplicationFocus(bool focused) { if (!focused && Me && Me.Active && !Me.Controls.Scripted) Pause(true); }

        void Update()
        {
            if (Me && Me.Controls.Pause) { Me.Controls.Pause = false; Pause(!Paused); }
            // Letting a click through as an attack the instant a menu closes would be rude, so menus wait for a beat on death.
            if (Menu != null && (Now != Phase.Dead || Real.Time - Since > 1.2f)) Menu.Update(sheet);
            bool free = Menu != null;
            if (!Application.isBatchMode)
            {
                Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = free;
            }
            if (Paused) return;
            Score.Step(Time.deltaTime);

            switch (Now)
            {
                case Phase.Title:
                    // They do fall out with each other, so keep a few coming.
                    if (Creature.All.Count < 5 && Time.time >= nextSpawn)
                    {
                        nextSpawn = Time.time + 5f;
                        var at = SwampWorld.Current.Room(Quaternion.Euler(0, Random.value * 360f, 0) * Vector3.forward * 14f);
                        Waves.Arrive(Random.value < .25f ? Beast.Stilt : Beast.Tick, at, Random.value * 360f);
                    }
                    break;
                case Phase.Arriving:
                    if (Time.time >= nextSpawn) Enter(Phase.Fight);
                    break;
                case Phase.Fight:
                    if (Wave.Queue.Count > 0) { if (Creature.All.Count < Wave.Crowd && Time.time >= nextSpawn) SpawnNext(); }
                    else if (Creature.All.Count == 0 && FindAnyObjectByType<Bang>() == null) Clear();
                    break;
                case Phase.Cleared:
                    if (Time.time - phaseAt < 1.7f) break;
                    if (taken.Count > 0 && chosenFor == WaveNumber) NextWave();
                    else { chosenFor = WaveNumber; Offer(); }
                    break;
            }
        }

        int chosenFor;

        void LateUpdate()
        {
            if (Now != Phase.Title || !Me) return;
            var eye = TitleView(Real.Time * .045f + .6f);
            Me.Eye.transform.SetPositionAndRotation(eye.position, eye.rotation);
        }

        /// <summary>What there is to see behind the title, on its way round the fire.</summary>
        public static Pose TitleView(float a)
        {
            // Just outside the stones, over their tops and up at what hangs between the giants.
            var at = new Vector3(Mathf.Sin(a) * 8.6f, 0, Mathf.Cos(a) * 8.6f);
            at.y = Mathf.Max(Terra.At(at), Terra.WaterLevel) + 3.3f;
            return new Pose(at, Quaternion.LookRotation(new Vector3(0, 6.4f, 0) - at + Vector3.Cross(Vector3.up, at) * .3f));
        }
    }

    public static class Waves
    {
        /// <summary>How much room it needs on its way, measured from the middle.</summary>
        public static float Girth(Beast beast) => beast switch { Beast.Grandfather => 3.4f, Beast.Slab => 1.7f, Beast.Wyrm => .6f, Beast.Gawper or Beast.Bolter => 1.45f, Beast.Bulwark => 2f, Beast.Steeplejack => 4f, _ => 1f };

        /// <summary>Brings a monster up out of the bog somewhere at the edge of things, facing the player.</summary>
        public static Creature Arrive(Beast beast, Vector3 player, System.Random rng)
        {
            var world = SwampWorld.Current;
            var at = world.Level == Level.Titans ? world.Approach(player, rng, Girth(beast)) : world.RandomEdge(player, rng, Girth(beast), beast == Beast.Wyrm ? 4.6f : 0);
            var to = (player - at).Flat();
            return Arrive(beast, at, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
        }

        /// <summary>Brings a monster up out of the bog with a splash.</summary>
        public static Creature Arrive(Beast beast, Vector3 at, float yaw)
        {
            var c = Wave.Spawn(beast, at, yaw);
            float size = Mathf.Clamp(c.TotalMass / 200f, .3f, 3f);
            if (Terra.IsWet(at)) for (int i = 0; i < 3; i++) Fx.Ripple(at + Random.insideUnitSphere * size, 1f);
            Fx.Dust(at, size);
            if (c is Titan giant) giant.Roar(); else Sfx.Play(Sound.Splash, at, .5f + size * .2f, 1.3f - size * .2f);
            return c;
        }
    }
}
