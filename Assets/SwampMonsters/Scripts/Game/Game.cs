using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace SwampMonsters
{
    /// <summary>
    /// Runs the show. Put this on one object in an empty scene and press play: it builds the swamp, the player and the
    /// interface, then sends monsters until the time is up, and after that the boss.
    /// </summary>
    [DefaultExecutionOrder(-10)]    // after the player has read the controls, before the weapons use them up
    public sealed class Game : MonoBehaviour
    {
        public enum Phase { Title, Fight, Boss, Won, Dead }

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
        /// <summary>Minutes begun since the start of the run.</summary>
        public int WaveNumber { get; private set; }
        /// <summary>1, and one more every time somebody stays on after the boss.</summary>
        public int Round { get; private set; } = 1;
        /// <summary>Seconds until the boss comes, and seconds since the beginning.</summary>
        public float TimeLeft { get; private set; }
        public float Survived { get; private set; }
        public Growth Growth { get; private set; } = new();
        /// <summary>The cards on the table, while there are any.</summary>
        public Choice Choice { get; private set; }
        public Frenzy Frenzy { get; private set; } = new(4, 2.5f);
        /// <summary>Nobody else turns up for now, and no chests either.</summary>
        [System.NonSerialized] public bool Quiet;
        public Score Score { get; private set; } = new();
        public Menu Menu { get; private set; }
        public Hud Hud { get; private set; }
        public string Killer { get; private set; } = "";
        /// <summary>Where this run is, or the last one was.</summary>
        public Level Level { get; private set; }
        /// <summary>The best so far in the place this is about.</summary>
        public int Best { get => best[(int)Level]; private set => best[(int)Level] = value; }
        /// <summary>In whole seconds.</summary>
        public int BestTime { get => bestTime[(int)Level]; private set => bestTime[(int)Level] = value; }
        public (int points, int seconds) Record(Level where) => (best[(int)where], bestTime[(int)where]);
        /// <summary>Whether the last run ended between somebody's teeth.</summary>
        public bool Eaten { get; private set; }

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
        float nextSpawn, look;
        int fed;
        /// <summary>How many of this lot are still to come, and when the next chest does.</summary>
        int coming;
        float nextChest;
        /// <summary>What has come out of chests and not been looked at yet.</summary>
        readonly Queue<Chest.Prize> found = new();
        readonly List<Creature> bosses = new();
        readonly Dictionary<Charm, int> taken = new();
        Lure lure;
        readonly int[] best = new int[2], bestTime = new int[2];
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

            foreach (Level l in System.Enum.GetValues(typeof(Level))) { best[(int)l] = Recall(Key("Best", l), 0); bestTime[(int)l] = Recall(Key("BestTime", l), 0); }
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
            Fury.Calm();
            Creature.Died -= Tally;
            Tricks.Called -= Trick;
            (Physics.gravity, Time.fixedDeltaTime, Time.maximumDeltaTime) = (oldGravity, oldStep, oldMost);
            Layers.Restore();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (canvas) Destroy(canvas.gameObject);
        }

        void Enter(Phase p) { Now = p; Since = Real.Time; }

        /// <summary>Everything from the last run goes, whatever state it was left in.</summary>
        void Sweep()
        {
            Feel.Paused = false; Feel.Focus = 1f; Feel.Calm();
            Paused = false;
            for (int i = Wire.All.Count - 1; i >= 0; i--) Destroy(Wire.All[i].gameObject);
            Wire.All.Clear();
            foreach (var c in Creature.All.ToArray()) Destroy(c.gameObject);
            Creature.All.Clear();
            Tooth.Clear();
            Chest.Clear();
            Shot.Clear();
            Trace.Clear();
            found.Clear();
            Fury.Calm();
            coming = 0;
            bosses.Clear();
            Choice = null;
            Quiet = false;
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
            Growth = new Growth();
            Round = 1;
            fed = 0;
            TimeLeft = Survived = 0;
        }

        /// <summary>Makes sure of a place like that nobody has had a run in yet.</summary>
        void GoTo(Level where)
        {
            Level = Music.Where = where;
            Frenzy = Frenzy.In(where);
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
            MainMenu();
        }

        /// <summary>Whether the title screen is asking where to go.</summary>
        public bool PickingLevel { get; private set; }

        void MainMenu()
        {
            PickingLevel = false;
            Menu = Options(new Menu { At = new Vector2(130, 490) }.Add("PLAY", LevelMenu)).Add("QUIT", Quit);
        }

        void LevelMenu()
        {
            PickingLevel = true;
            Menu = new Menu { At = new Vector2(130, 400) };
            foreach (var (where, name, about) in Places) Menu.Add(name, () => Begin(where), about);
            Menu.Add("BACK", MainMenu);
        }

        public static readonly (Level where, string name, string about)[] Places =
        {
            (Level.Swamp, "THE SWAMP", "MONSTERS BETWEEN GIANT TREES"),
            (Level.Titans, "THE DROWNED TOWN", "TITANS, AND ROOFTOPS TO FLY FROM"),
        };

        void ShowLevels() { ShowTitle(); LevelMenu(); }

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
            PickingLevel = false;
            StartRound();
            nextChest = Time.time + 6f;
        }

        // ---- the clock ----

        /// <summary>What comes now, for a minute.</summary>
        void NextMinute()
        {
            WaveNumber++;
            Fury.Rise(WaveNumber, Level);
            Bring(Wave.Number(WaveNumber, rng, Level));
        }

        void Bring(Wave w)
        {
            Wave = w;
            coming = 0;
            air.Set(w.Mood, WaveNumber == 1 ? .5f : 5f);
            Music.Heat = w.Boss ? 2f : 1f;
            Hud.Banner(w.Title, w.Hint, 3.6f);
            Sfx.Play(Sound.Bell, Me.Position, 1f, w.Boss ? .5f : 1f);
            nextSpawn = Time.time + (WaveNumber == 1 || w.Boss ? 2.2f : 1f);
        }

        void Run(float dt)
        {
            Survived += dt;
            if (Now == Phase.Fight)
            {
                float before = TimeLeft;
                TimeLeft = Mathf.Max(0, TimeLeft - dt);
                if (TimeLeft < 10f && Mathf.CeilToInt(before) != Mathf.CeilToInt(TimeLeft)) Sfx.Play(Sound.Tick, Me.Position, .8f, TimeLeft < 3f ? 1.4f : 1f);
                if (TimeLeft <= 0) { Enter(Phase.Boss); bosses.Clear(); Bring(Wave.Last(Round, Level)); }
                else if (WaveNumber < Round * Wave.Minutes && (Round * Wave.Minutes - WaveNumber) * Wave.Length >= TimeLeft) NextMinute();
            }
            if (Now == Phase.Boss && Wave.Queue.Count == 0 && bosses.Count > 0 && !bosses.Exists(b => b && b.Alive)) { Win(); return; }
            if (Quiet) return;
            Stock();
            if (Time.time < nextSpawn) return;
            // Nobody has to make room for the boss.
            bool star = Wave.Boss && Wave.Queue.Count > 0;
            if (!star && Creature.All.Count >= Wave.Crowd) return;
            var c = Waves.Arrive(Wave.Next(rng), Me.Position, rng);
            if (star) bosses.Add(c);
            // One after the other, so that they come from different sides and not all in the same frame.
            if (star) { nextSpawn = Time.time + 1f; return; }
            if (coming <= 0) coming = Wave.Pack;
            coming--;
            nextSpawn = Time.time + (coming > 0 ? .2f : Wave.Every * (Creature.All.Count < 3 ? .5f : 1f));
        }

        /// <summary>There are always a few chests about, and never the moment you have emptied one.</summary>
        void Stock()
        {
            if (Time.time < nextChest) return;
            nextChest = Time.time + Random.Range(25f, 45f);
            if (Chest.All.Count < 3) Chest.Hide(Me.Position, rng);
        }

        /// <summary>The boss is dead, and so the place is yours. Whoever likes can stay for a harder round.</summary>
        void Win()
        {
            Enter(Phase.Won);
            Music.Heat = 0;
            Feel.Slow(.25f, 1.2f);
            Score.Bonus(500 * Round);
            foreach (var c in Creature.All.ToArray()) c.Die(Source.None);
            Tooth.CallAll();
            Me.Active = false;
            Remember();
            Sfx.Play(Sound.Bell, Me.Position, 1f, 1.5f);
            Menu = new Menu { At = new Vector2(130, 380) }.Add("CARRY ON", CarryOn, "ANOTHER ROUND, AND A HARDER ONE").Add("LEVELS", ShowLevels).Add("TITLE", ShowTitle);
        }

        void CarryOn()
        {
            Round++;
            Menu = null;
            Me.Active = true;
            Me.Heal(999);
            StartRound();
        }

        void StartRound()
        {
            TimeLeft = Wave.Minutes * Wave.Length;
            Enter(Phase.Fight);
            NextMinute();
        }

        // ---- levelling up ----

        void Grow()
        {
            if (Score.Points > fed) { Growth.Gain(Score.Points - fed); fed = Score.Points; }
            // Not in the middle of a stroke, nor in somebody's fist.
            var arms = Me.Arsenal;
            if ((Growth.Owed == 0 && found.Count == 0) || !Me.Alive || Me.Holder || arms.Rack == null || arms.Held.Charging) return;
            if (Growth.Owed == 0) { Unpack(found.Dequeue()); return; }
            int rank = Growth.Rank - Growth.Owed + 1;
            Growth.Settle();
            Me.Heal(10);
            var hand = Hand(rank == 2 || rng.NextDouble() < WeaponOften);
            Sfx.Play(Sound.Heal, Me.Position, 1f, .8f);
            if (hand.Count == 0) { Me.Heal(30); Hud.Call("LEVEL " + rank, 0); return; }
            Offer(hand, "LEVEL " + rank, "TAKE ONE");
        }

        /// <summary>After the first level, which always brings one: how often there is a weapon among the cards.</summary>
        const float WeaponOften = .3f;

        Tool[] Carried => System.Array.ConvertAll(Me.Arsenal.Rack, w => w.Kind);

        /// <summary>Three cards, the last of which may be a weapon.</summary>
        List<Charm> Hand(bool weapon)
        {
            var hand = Charm.Draw(rng, taken, weapon ? 2 : 3, Level, Carried);
            if (weapon) hand.Add(Charm.Arm(rng, Carried));
            return hand;
        }

        void Offer(List<Charm> hand, string title, string under)
        {
            Show(new Choice(hand, title, under, c => taken.TryGetValue(c, out int n) ? n : 0, it => { if (it.Shows is { } tool) PutDown(tool, () => Offer(hand, title, under)); else Choose(it); }));
        }

        void Show(Choice cards)
        {
            Choice = cards;
            Feel.Paused = true;
            Me.Active = false;
        }

        /// <summary>There are two hands' worth of weapons and no more. Asks which of them goes.</summary>
        /// <param name="never">What happens if neither does.</param>
        void PutDown(Tool tool, System.Action never)
        {
            var it = System.Array.Find(Charm.Weapons, c => c.Shows == tool);
            var cards = new List<Charm>();
            foreach (var w in Me.Arsenal.Rack) cards.Add(new Charm { Name = w.Title, Line = "PUT DOWN THE " + w.Title + ", TAKE THE " + it.Name, Branch = Branch.Weapon, Shows = w.Kind });
            var keep = new Charm { Name = "NEITHER", Line = "KEEP WHAT YOU HAVE", Branch = Branch.Body, Most = 0 };
            cards.Add(keep);
            Show(new Choice(cards, it.Name, "WHICH ONE DOES IT REPLACE?", _ => 0, which =>
            {
                if (which == keep) { never(); return; }
                Me.Arsenal.Swap(cards.IndexOf(which), tool);
                Resume(it.Name);
            }));
        }

        /// <summary>Something has come out of a chest.</summary>
        public void Found(Chest.Prize what, Vector3 at)
        {
            if (Now is not (Phase.Fight or Phase.Boss)) return;
            switch (what)
            {
                case Chest.Prize.Teeth: Tooth.Drop(at, Mathf.Max(20, Growth.Need * 2 / 5), 12); Hud.Call("TEETH", 0); break;
                case Chest.Prize.Healing: Me.Heal(35); Gland.Drop(at, 3); Sfx.Play(Sound.Heal, at, 1f); Hud.Call("PATCHED UP", 0); break;
                default: found.Enqueue(what); break;         // cards wait for a quiet moment, as they do with a level
            }
        }

        void Unpack(Chest.Prize what)
        {
            Sfx.Play(Sound.Heal, Me.Position, 1f, .8f);
            if (what == Chest.Prize.Weapon) { var it = Charm.Arm(rng, Carried); PutDown(it.Shows.Value, () => Resume("LEFT IT")); return; }
            var hand = Hand(false);
            if (hand.Count == 0) { Me.Heal(30); Hud.Call("PATCHED UP", 0); return; }
            Offer(hand, "A CHEST", "TAKE ONE");
        }

        void Choose(Charm it)
        {
            it.Take(Me);
            taken[it] = taken.TryGetValue(it, out int n) ? n + 1 : 1;
            Resume(it.Name);
        }

        void Resume(string call)
        {
            Choice = null;
            Hud.Call(call, 0);
            Sfx.Play(Sound.Latch, Me.Position, .8f, .8f);
            Feel.Paused = false;
            Me.Active = Me.Alive;
            Me.Arsenal.Drum.Hang(.7f);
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
            if (Now is Phase.Title or Phase.Won or Phase.Dead) return;
            Score.Kill(c.Worth);
            var at = c.Position;
            if (Frenzy.Kill()) { Hud.Call("FRENZY", 0); if (Me) { Me.Heal(Frenzy.Heals); Sfx.Play(Sound.Heal, Me.Position, .5f, 1.5f); } }
            if (by != Source.Sulphur && c.Worth < 1000 && Random.value < (c is Titan ? Chest.FromGiant : Chest.FromSmall)) Chest.Place(at);
            Tooth.Drop(at, Mathf.Max(1, c.Worth / 2), c.Worth >= 1000 ? 14 : Mathf.Clamp(c.Worth / 12, 1, 6));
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
                if (Me.Arsenal.Rack != null) foreach (var w in Me.Arsenal.Rack) if (w is Sword blade) blade.Meter = Mathf.Min(1f, blade.Meter + (giant ? .4f : .12f));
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
            Menu = new Menu { At = new Vector2(130, 380) }.Add("AGAIN", Begin).Add("LEVELS", ShowLevels).Add("TITLE", ShowTitle);
        }

        void Remember()
        {
            Best = Mathf.Max(Best, Score.Points);
            BestTime = Mathf.Max(BestTime, Mathf.FloorToInt(Survived));
            if (!Remembers) return;
            PlayerPrefs.SetInt(Key("Best", Level), Best);
            PlayerPrefs.SetInt(Key("BestTime", Level), BestTime);
            PlayerPrefs.Save();
        }

        // ---- every frame ----

        public void Pause(bool on)
        {
            if (on == Paused || Choice != null || (on && Now is Phase.Title or Phase.Won or Phase.Dead)) return;
            Paused = Feel.Paused = on;
            if (Me) Me.Active = !on && Me.Alive;
            Menu = on ? Options(new Menu { At = new Vector2(130, 620) }.Add("BACK TO IT", () => Pause(false))).Add("START AGAIN", Begin).Add("TITLE", ShowTitle) : null;
        }

        void OnApplicationFocus(bool focused) { if (!focused && Me && Me.Active && !Me.Controls.Scripted) Pause(true); }

        void Update()
        {
            if (Me && Me.Controls.Pause) { Me.Controls.Pause = false; if (PickingLevel) MainMenu(); else Pause(!Paused); }
            // Letting a click through as an attack the instant a menu closes would be rude, so menus wait for a beat on death.
            Choice?.Update(sheet);
            if (Menu != null && (Now is not (Phase.Dead or Phase.Won) || Real.Time - Since > 1.2f)) Menu.Update(sheet);
            bool free = Menu != null || Choice != null;
            if (!Application.isBatchMode)
            {
                Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = free;
            }
            if (Paused || Choice != null) return;
            Score.Step(Time.deltaTime);
            Frenzy.Step(Time.deltaTime);
            if (Me) Me.Hurry = Frenzy.On ? Frenzy.Speed : 1f;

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
                case Phase.Fight:
                case Phase.Boss:
                    Run(Time.deltaTime);
                    if (Now is Phase.Fight or Phase.Boss) Grow();
                    break;
            }
        }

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
