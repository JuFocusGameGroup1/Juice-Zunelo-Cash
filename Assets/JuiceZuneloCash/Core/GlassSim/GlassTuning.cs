namespace JuiceZuneloCash.Core.GlassSim
{
    public static class GlassTuning
    {
        public const float Slop = 0.0005f;
        public const int StepHz = 60;
        public const int MaxStepsPerFrame = 2;

        public static class Slide
        {
            public const float DecayBase = 0.1398f;
            public const float RestSpeed = 0.0098f;
            public const float SpeedCap = 50f;
            public const float GrowthRate = 6f;
        }

        public static class Contact
        {
            public const float Bounciness = 0f;
            public const float RestitutionThreshold = 0.9756f;
            public const float Grip = 0.15f;
            public const bool ChainDamping = true;
            public const float ChainHopHeft = 1.4f;
            public const int ChainFreeHops = 1;
            public const float ChainSettleSpeed = 0.5f;
            public const float ToiFloor = 0.0001f;
            public const float SoftenStartSpeed = 100f;
            public const float SoftenEndSpeed = 200f;
            public const bool JuiceDamping = false;
        }

        public static class Solver
        {
            public const int VelocityIterations = 10;
            public const int PositionIterations = 10;
            public const float PositionBias = 0.2f;
        }

        public static class Fusion
        {
            public const float FuseGap = 0.1f;
            public const float PullRange = 0.5f;
            public const float PullStrength = 0f;
            public const float Cooldown = 0f;
            public const float BodyRadiusBoost = 1.1f;
            public const float RimRadiusBoost = 1f;
            public const float FootDepthBoost = 2.25f;
            public const float PairGap = 0f;
            public const bool PackAllowanceBehind = false;
            public const float BombFootprintScale = 0.8f;
        }

        public static class Table
        {
            public const float WallBounce = 0f;
            public const float WallGrip = 0.17f;
            public const float CornerCalm = 1f;
            public const float CornerReach = 0.8f;
            public const float DozeSpeed = 0f;
            public const float FarEdgeDepthScale = 0.35f;
            public const float RailInwardBias = 0f;
        }

        public static class Launch
        {
            public const float OriginY = -9.25f;
            public const float Speed = 44.08f;
            public const float Tier1Speed = 41.72f;
            public const float RearmDelay = 0.2f;
        }

        public static class Shooter
        {
            public const float FlightDecayBase = 0.9f;
            public const int MaxRicochets = 4;
            public const float RicochetKeepHeadOn = 0.6f;
            public const float RicochetKeepGlancing = 0.9f;
            public const float RicochetMinSpeed = 6f;
            public const float ImpactKeep = 1f;
            public const float ImpactBounce = 0.25f;
            public const float ImpactGrip = 0.1f;
            public const float ImpactSpeedCap = 16f;
        }

        public static class Failure
        {
            public const float LineY = -6.5f;
            public const float AlertZone = 3f;
            public const float AlertSettleSpeed = 2f;
            public const float AlertOnDelay = 0.4f;
            public const float SpawnGrace = 0.7f;
        }
    }
}
