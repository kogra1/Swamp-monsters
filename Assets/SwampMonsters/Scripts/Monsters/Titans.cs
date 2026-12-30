namespace SwampMonsters
{
    /// <summary>The common giant. Fat, slow, and very interested in you.</summary>
    public sealed class Gawper : Titan
    {
        public override string Title => "GAWPER";
        public override int Worth => 60;
        protected override Beast Kind => Beast.Gawper;
        protected override void Temper() { WalkSpeed = 4.4f; StepTime = .62f; TurnRate = 44f; Slack = .4f; Hunch = 9f; CrawlSpeed = 2.6f; }
    }

    /// <summary>All arms, legs and teeth. It runs.</summary>
    public sealed class Bolter : Titan
    {
        public override string Title => "BOLTER";
        public override int Worth => 80;
        protected override Beast Kind => Beast.Bolter;
        protected override void Temper() { WalkSpeed = 8.8f; StepTime = .33f; TurnRate = 90f; Accel = 11f; Hunch = 20f; CrawlSpeed = 4.4f; Footing = .8f; Leaps = true; Throws = false; }
    }

    /// <summary>Bone over its nape and its shins. The hammer cracks it; the sword only rings on it.</summary>
    public sealed class Bulwark : Titan
    {
        public override string Title => "BULWARK";
        public override int Worth => 150;
        protected override Beast Kind => Beast.Bulwark;
        protected override void Temper() { WalkSpeed = 4.8f; StepTime = .74f; TurnRate = 34f; Hunch = 11f; CrawlSpeed = 3f; Footing = 2.2f; Stone = 21f; }
    }

    /// <summary>As tall as the church tower, and nothing on it but muscle.</summary>
    public sealed class Steeplejack : Titan
    {
        public override string Title => "STEEPLEJACK";
        public override int Worth => 1200;
        protected override Beast Kind => Beast.Steeplejack;
        protected override void Temper() { WalkSpeed = 5.6f; StepTime = 1.15f; TurnRate = 20f; Accel = 5f; Hunch = 5f; GetUpTime = 3.4f; CrawlSpeed = 4.2f; Footing = 4f; Lives = 3; Stone = 27f; Steams = true; }
    }
}
