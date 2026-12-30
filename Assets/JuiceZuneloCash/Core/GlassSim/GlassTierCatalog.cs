// Generated from tier_definitions.json and tier_catalogs.json (GlassTierCatalog path_id 3963).
namespace JuiceZuneloCash.Core.GlassSim
{
    public struct GlassTierDefinition
    {
        public int Tier;
        public float Heft;
        public float BodyRadius;
        public float RimRadius;
        public GlassVec2 FootShift;
        public float FootDepth;
        public float FootDepthOverride;
        public float PackDepthScale;
        public float EdgeReach;
        public float FarReach;
    }

    public static class GlassTierCatalog
    {
        public const int PairContactTiers = 17;
        public const bool OwnArtFootprints = true;
        public static readonly GlassVec2[] MeasuredPairContact = null;

        public static readonly GlassTierDefinition[] Definitions = new GlassTierDefinition[17]
        {
            new GlassTierDefinition
            {
                Tier = 1, Heft = 0.53f, BodyRadius = 0.72f, RimRadius = 0.56f,
                FootShift = new GlassVec2(0f, -0.68f),
                FootDepth = 0.29f, FootDepthOverride = 0f, PackDepthScale = 1f,
                EdgeReach = 0.23f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 2, Heft = 0.73f, BodyRadius = 0.81f, RimRadius = 0.65f,
                FootShift = new GlassVec2(0f, -0.73f),
                FootDepth = 0.36f, FootDepthOverride = 0f, PackDepthScale = 1f,
                EdgeReach = 0.26f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 3, Heft = 0.78f, BodyRadius = 0.88f, RimRadius = 0.73f,
                FootShift = new GlassVec2(0.04f, -1f),
                FootDepth = 0.35f, FootDepthOverride = 0f, PackDepthScale = 1f,
                EdgeReach = 0.33f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 4, Heft = 1f, BodyRadius = 0.95f, RimRadius = 0.76f,
                FootShift = new GlassVec2(-0.08f, -1.2f),
                FootDepth = 0.42f, FootDepthOverride = 0f, PackDepthScale = 1f,
                EdgeReach = 0.39f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 5, Heft = 1.08f, BodyRadius = 1.06f, RimRadius = 0.98f,
                FootShift = new GlassVec2(-0.1f, -1.36f),
                FootDepth = 0.4f, FootDepthOverride = 0f, PackDepthScale = 1f,
                EdgeReach = 0f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 6, Heft = 1.3f, BodyRadius = 1.14f, RimRadius = 1.06f,
                FootShift = new GlassVec2(-0.14f, -1.94f),
                FootDepth = 0.45f, FootDepthOverride = 0f, PackDepthScale = 1f,
                EdgeReach = 0f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 7, Heft = 1.68f, BodyRadius = 1.28f, RimRadius = 1.06f,
                FootShift = new GlassVec2(-0.03f, -2.12f),
                FootDepth = 0.52f, FootDepthOverride = 0f, PackDepthScale = 1f,
                EdgeReach = 0f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 8, Heft = 2.29f, BodyRadius = 1.7f, RimRadius = 1.52f,
                FootShift = new GlassVec2(0.28f, -2.2f),
                FootDepth = 0.52f, FootDepthOverride = 0f, PackDepthScale = 1f,
                EdgeReach = 0f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 9, Heft = 3.38f, BodyRadius = 1.83f, RimRadius = 1.39f,
                FootShift = new GlassVec2(-0.02f, -2.2f),
                FootDepth = 0.73f, FootDepthOverride = 0f, PackDepthScale = 0.7f,
                EdgeReach = 0.7f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 10, Heft = 6.64f, BodyRadius = 2.07f, RimRadius = 1.76f,
                FootShift = new GlassVec2(-0.47f, -2.15f),
                FootDepth = 0.85f, FootDepthOverride = 0.85f, PackDepthScale = 0.7f,
                EdgeReach = 0.72f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 11, Heft = 7.2f, BodyRadius = 1.92f, RimRadius = 2.13f,
                FootShift = new GlassVec2(0.01f, -2.26f),
                FootDepth = 0.97f, FootDepthOverride = 0f, PackDepthScale = 0.7f,
                EdgeReach = 0.75f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 12, Heft = 7.2f, BodyRadius = 1.68f, RimRadius = 1.87f,
                FootShift = new GlassVec2(-0.03f, -2.07f),
                FootDepth = 1.1f, FootDepthOverride = 0f, PackDepthScale = 0.7f,
                EdgeReach = 0.75f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 13, Heft = 7.2f, BodyRadius = 1.87f, RimRadius = 2.07f,
                FootShift = new GlassVec2(-0.01f, -2.32f),
                FootDepth = 0.89f, FootDepthOverride = 0f, PackDepthScale = 0.7f,
                EdgeReach = 0.75f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 14, Heft = 7.2f, BodyRadius = 1.67f, RimRadius = 1.86f,
                FootShift = new GlassVec2(-0.01f, -2.62f),
                FootDepth = 0.6f, FootDepthOverride = 0f, PackDepthScale = 0.7f,
                EdgeReach = 0f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 15, Heft = 7.2f, BodyRadius = 1.85f, RimRadius = 2.05f,
                FootShift = new GlassVec2(-0.13f, -2.48f),
                FootDepth = 0.72f, FootDepthOverride = 0f, PackDepthScale = 0.7f,
                EdgeReach = 0f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 16, Heft = 7.2f, BodyRadius = 1.86f, RimRadius = 2.07f,
                FootShift = new GlassVec2(-0.27f, -1.93f),
                FootDepth = 1.32f, FootDepthOverride = 0f, PackDepthScale = 0.7f,
                EdgeReach = 0.75f, FarReach = 0f
            },
            new GlassTierDefinition
            {
                Tier = 17, Heft = 1.6f, BodyRadius = 0.95f, RimRadius = 0.9f,
                FootShift = new GlassVec2(0f, -0.94000006f),
                FootDepth = 0.42f, FootDepthOverride = 0f, PackDepthScale = 1f,
                EdgeReach = 0.26f, FarReach = 0f
            },
        };

        public static readonly GlassVec2[] PairContact = new GlassVec2[289]
        {
            new GlassVec2(0.79679996f, 0.79679996f), new GlassVec2(0.79679996f, 0.89100003f), new GlassVec2(0.79199994f, 0.91040003f), new GlassVec2(0.79199994f, 1.0054001f),
            new GlassVec2(0.79199994f, 1.1408f), new GlassVec2(0.79679996f, 1.1462f), new GlassVec2(0.79679996f, 1.2538f), new GlassVec2(0.79679996f, 1.8439999f),
            new GlassVec2(0.7104f, 1.6444001f), new GlassVec2(0.79679996f, 2.26f), new GlassVec2(0.7632f, 2.3179f), new GlassVec2(0.78239995f, 2.0895002f),
            new GlassVec2(0.78239995f, 2.2508001f), new GlassVec2(0.75839996f, 1.2774f), new GlassVec2(0.7632f, 2.1308f), new GlassVec2(0.79199994f, 2.2891002f),
            new GlassVec2(0.71519995f, 1.045f), new GlassVec2(0.89100003f, 0.79679996f), new GlassVec2(0.89100003f, 0.89100003f), new GlassVec2(0.8802f, 0.91040003f),
            new GlassVec2(0.88560003f, 0.9973f), new GlassVec2(0.8802f, 1.1408f), new GlassVec2(0.88560003f, 1.1462f), new GlassVec2(0.88560003f, 1.2538f),
            new GlassVec2(0.88560003f, 1.8439999f), new GlassVec2(0.8154f, 1.6298001f), new GlassVec2(0.89100003f, 2.26f), new GlassVec2(0.8802f, 2.2865f),
            new GlassVec2(0.8802f, 2.0895002f), new GlassVec2(0.8694f, 2.2508001f), new GlassVec2(0.8586f, 1.2617f), new GlassVec2(0.864f, 2.1151001f),
            new GlassVec2(0.8748f, 2.3048003f), new GlassVec2(0.837f, 1.0354999f), new GlassVec2(0.9256f, 0.7872f), new GlassVec2(0.9324f, 0.8694f),
            new GlassVec2(0.9596f, 0.9648f), new GlassVec2(0.9596f, 1.0135001f), new GlassVec2(0.9528f, 1.1848f), new GlassVec2(0.9596f, 1.1579999f),
            new GlassVec2(0.9596f, 1.2931f), new GlassVec2(0.9596f, 1.8575999f), new GlassVec2(0.9528f, 1.7466002f), new GlassVec2(0.9596f, 2.275f),
            new GlassVec2(0.9528f, 2.3964f), new GlassVec2(0.946f, 2.1052003f), new GlassVec2(0.9528f, 2.3293002f), new GlassVec2(0.946f, 1.3716f),
            new GlassVec2(0.946f, 2.2250001f), new GlassVec2(0.9596f, 2.3362002f), new GlassVec2(0.9596f, 1.0545f), new GlassVec2(1.0358f, 0.79199994f),
            new GlassVec2(1.0358f, 0.88560003f), new GlassVec2(1.1006f, 0.958f), new GlassVec2(1.0682f, 1.0135001f), new GlassVec2(1.1006f, 1.2112f),
            new GlassVec2(1.0925f, 1.1933999f), new GlassVec2(1.1006f, 1.3324f), new GlassVec2(1.1006f, 1.8439999f), new GlassVec2(1.0763f, 1.9218001f),
            new GlassVec2(1.1006f, 2.275f), new GlassVec2(1.1006f, 2.3964f), new GlassVec2(1.1006f, 2.1209002f), new GlassVec2(1.1006f, 2.345f),
            new GlassVec2(1.0763f, 1.5129f), new GlassVec2(1.0925f, 2.3035002f), new GlassVec2(0.9872f, 2.3205001f), new GlassVec2(0.94670004f, 1.0545f),
            new GlassVec2(1.1032f, 0.79199994f), new GlassVec2(1.1032f, 0.88560003f), new GlassVec2(1.1384f, 0.9648f), new GlassVec2(1.1295999f, 1.0135001f),
            new GlassVec2(1.1472f, 1.1936f), new GlassVec2(1.0855999f, 1.2405999f), new GlassVec2(1.112f, 1.3586f), new GlassVec2(1.1295999f, 1.8575999f),
            new GlassVec2(1.0855999f, 1.9948001f), new GlassVec2(1.1472f, 2.275f), new GlassVec2(1.1384f, 2.3964f), new GlassVec2(1.1472f, 2.1209002f),
            new GlassVec2(1.1472f, 2.345f), new GlassVec2(1.0855999f, 1.6228001f), new GlassVec2(1.1032f, 2.3349001f), new GlassVec2(1.0943999f, 2.2734003f),
            new GlassVec2(1.0416f, 0.988f), new GlassVec2(1.1076f, 0.7872f), new GlassVec2(1.1076f, 0.8802f), new GlassVec2(1.1312f, 0.958f),
            new GlassVec2(1.1194f, 1.0054001f), new GlassVec2(1.2138f, 1.2288f), new GlassVec2(1.2138f, 1.2878f), new GlassVec2(1.2138f, 1.411f),
            new GlassVec2(1.1666f, 1.8439999f), new GlassVec2(1.202f, 2.0094001f), new GlassVec2(1.1784f, 2.2450001f), new GlassVec2(1.1312f, 2.3964f),
            new GlassVec2(1.2138f, 2.0581002f), new GlassVec2(1.1902f, 2.3293002f), new GlassVec2(1.143f, 1.8112f), new GlassVec2(1.202f, 2.3506002f),
            new GlassVec2(1.0722f, 2.3205001f), new GlassVec2(1.0604f, 1.026f), new GlassVec2(1.2089999f, 0.78239995f), new GlassVec2(1.2089999f, 0.8748f),
            new GlassVec2(1.2482998f, 0.9648f), new GlassVec2(1.2351998f, 1.0054001f), new GlassVec2(1.3661999f, 1.2376001f), new GlassVec2(1.3792999f, 1.2995999f),
            new GlassVec2(1.3530998f, 1.4634f), new GlassVec2(1.3399998f, 1.8575999f), new GlassVec2(1.3530998f, 2.0094001f), new GlassVec2(1.3530998f, 2.23f),
            new GlassVec2(1.2482998f, 2.3964f), new GlassVec2(1.3792999f, 2.0895002f), new GlassVec2(1.3399998f, 2.3293002f), new GlassVec2(1.3137999f, 1.9368001f),
            new GlassVec2(1.3792999f, 2.3349001f), new GlassVec2(1.2875998f, 2.35f), new GlassVec2(1.1303998f, 1.007f), new GlassVec2(1.8824002f, 0.79199994f),
            new GlassVec2(1.8824002f, 0.88560003f), new GlassVec2(1.8824002f, 0.9648f), new GlassVec2(1.8824002f, 1.0135001f), new GlassVec2(1.8824002f, 1.1848f),
            new GlassVec2(1.8824002f, 1.3113999f), new GlassVec2(1.8824002f, 1.4634f), new GlassVec2(1.8824002f, 1.8575999f), new GlassVec2(1.7328001f, 2.0094001f),
            new GlassVec2(1.8824002f, 2.275f), new GlassVec2(1.8824002f, 2.3964f), new GlassVec2(1.8824002f, 2.1209002f), new GlassVec2(1.8688002f, 2.345f),
            new GlassVec2(1.8688002f, 1.8897f), new GlassVec2(1.8552002f, 2.3192f), new GlassVec2(1.8552002f, 2.2891002f), new GlassVec2(1.8280002f, 0.988f),
            new GlassVec2(1.6259999f, 0.70559996f), new GlassVec2(1.6552f, 0.783f), new GlassVec2(1.8304f, 0.9308f), new GlassVec2(1.7135999f, 0.98920006f),
            new GlassVec2(2.0348f, 1.2376001f), new GlassVec2(2.1224f, 1.2995999f), new GlassVec2(2.1516f, 1.4634f), new GlassVec2(2.137f, 1.8303999f),
            new GlassVec2(2.0202f, 2.0094001f), new GlassVec2(2.1662f, 2.095f), new GlassVec2(2.0494f, 2.2394f), new GlassVec2(2.1078f, 2.1209002f),
            new GlassVec2(2.1662f, 2.2037f), new GlassVec2(2.1662f, 2.1095002f), new GlassVec2(2.0932f, 2.3035002f), new GlassVec2(2.1662f, 2.35f),
            new GlassVec2(1.3632f, 1.0545f), new GlassVec2(2.28f, 0.79679996f), new GlassVec2(2.28f, 0.89100003f), new GlassVec2(2.28f, 0.9648f),
            new GlassVec2(2.28f, 1.0135001f), new GlassVec2(2.28f, 1.2376001f), new GlassVec2(2.28f, 1.3113999f), new GlassVec2(2.28f, 1.4634f),
            new GlassVec2(2.28f, 1.8575999f), new GlassVec2(2.28f, 2.0094001f), new GlassVec2(2.28f, 2.275f), new GlassVec2(2.28f, 2.3964f),
            new GlassVec2(2.28f, 2.1209002f), new GlassVec2(2.28f, 2.345f), new GlassVec2(2.2399998f, 2.1095002f), new GlassVec2(2.28f, 2.3506002f),
            new GlassVec2(2.28f, 2.35f), new GlassVec2(2.28f, 1.0545f), new GlassVec2(2.3607004f, 0.7632f), new GlassVec2(2.3450003f, 0.8694f),
            new GlassVec2(2.4392004f, 0.9648f), new GlassVec2(2.4392004f, 0.9973f), new GlassVec2(2.4392004f, 1.1936f), new GlassVec2(2.4392004f, 1.1697999f),
            new GlassVec2(2.4392004f, 1.3062f), new GlassVec2(2.4392004f, 1.8439999f), new GlassVec2(2.3450003f, 1.9802002f), new GlassVec2(2.4392004f, 2.275f),
            new GlassVec2(2.4392004f, 2.3964f), new GlassVec2(2.4392004f, 2.1209002f), new GlassVec2(2.4392004f, 2.345f), new GlassVec2(2.1095004f, 2.0624f),
            new GlassVec2(2.4392004f, 2.2564f), new GlassVec2(2.4392004f, 2.1635003f), new GlassVec2(2.2351003f, 0.969f), new GlassVec2(2.071f, 0.78239995f),
            new GlassVec2(2.071f, 0.88560003f), new GlassVec2(2.1181002f, 0.958f), new GlassVec2(2.0867002f, 1.0054001f), new GlassVec2(2.1181002f, 1.2112f),
            new GlassVec2(2.1181002f, 1.3113999f), new GlassVec2(2.1181002f, 1.4634f), new GlassVec2(2.1181002f, 1.8575999f), new GlassVec2(2.1024f, 1.9218001f),
            new GlassVec2(2.1181002f, 2.275f), new GlassVec2(2.1181002f, 2.3964f), new GlassVec2(2.1181002f, 2.1209002f), new GlassVec2(2.1181002f, 2.345f),
            new GlassVec2(2.0396001f, 2.0153f), new GlassVec2(2.1024f, 2.3192f), new GlassVec2(2.071f, 2.35f), new GlassVec2(2.071f, 1.0354999f),
            new GlassVec2(2.2551003f, 0.7872f), new GlassVec2(2.2551003f, 0.8802f), new GlassVec2(2.3493004f, 0.958f), new GlassVec2(2.3179002f, 1.0135001f),
            new GlassVec2(2.3650002f, 1.2376001f), new GlassVec2(2.3336003f, 1.2759999f), new GlassVec2(2.3493004f, 1.3979f), new GlassVec2(2.3650002f, 1.8303999f),
            new GlassVec2(2.3650002f, 1.9948001f), new GlassVec2(2.3650002f, 2.275f), new GlassVec2(2.3493004f, 2.3964f), new GlassVec2(2.3650002f, 2.1209002f),
            new GlassVec2(2.3650002f, 2.345f), new GlassVec2(2.2551003f, 2.1095002f), new GlassVec2(2.3650002f, 2.3349001f), new GlassVec2(2.2551003f, 2.35f),
            new GlassVec2(2.1923003f, 0.94049996f), new GlassVec2(1.2660002f, 0.73919994f), new GlassVec2(1.2660002f, 0.837f), new GlassVec2(1.4073002f, 0.9376f),
            new GlassVec2(1.3288002f, 0.9973f), new GlassVec2(1.7370002f, 1.1848f), new GlassVec2(2.0510004f, 1.3231999f), new GlassVec2(1.9882002f, 1.4634f),
            new GlassVec2(2.0510004f, 1.7487999f), new GlassVec2(1.6428002f, 2.0094001f), new GlassVec2(2.1138003f, 2.095f), new GlassVec2(2.0510004f, 2.0667f),
            new GlassVec2(2.0667002f, 1.9953002f), new GlassVec2(2.1138003f, 2.2037f), new GlassVec2(2.1138003f, 2.1095002f), new GlassVec2(1.8626002f, 2.2564f),
            new GlassVec2(2.1138003f, 2.35f), new GlassVec2(1.1090002f, 0.988f), new GlassVec2(2.1239002f, 0.7632f), new GlassVec2(2.1082003f, 0.8694f),
            new GlassVec2(2.2495003f, 0.9512f), new GlassVec2(2.1867003f, 1.0054001f), new GlassVec2(2.3123002f, 1.2376001f), new GlassVec2(2.2966003f, 1.2878f),
            new GlassVec2(2.3123002f, 1.411f), new GlassVec2(2.2809002f, 1.8303999f), new GlassVec2(2.3123002f, 2.0094001f), new GlassVec2(2.3123002f, 2.2450001f),
            new GlassVec2(2.2338002f, 2.3964f), new GlassVec2(2.2966003f, 2.1052003f), new GlassVec2(2.3123002f, 2.345f), new GlassVec2(1.9669002f, 2.1095002f),
            new GlassVec2(2.3123002f, 2.3506002f), new GlassVec2(2.1082003f, 2.35f), new GlassVec2(2.0611002f, 0.89299995f), new GlassVec2(2.35f, 0.79679996f),
            new GlassVec2(2.35f, 0.89100003f), new GlassVec2(2.35f, 0.9648f), new GlassVec2(2.35f, 1.0135001f), new GlassVec2(2.35f, 1.2376001f),
            new GlassVec2(2.35f, 1.3113999f), new GlassVec2(2.35f, 1.4634f), new GlassVec2(2.35f, 1.8575999f), new GlassVec2(2.35f, 2.0094001f),
            new GlassVec2(2.35f, 2.275f), new GlassVec2(2.35f, 2.3964f), new GlassVec2(2.35f, 2.1209002f), new GlassVec2(2.35f, 2.345f),
            new GlassVec2(2.35f, 1.9054f), new GlassVec2(2.35f, 2.3506002f), new GlassVec2(2.35f, 2.3362002f), new GlassVec2(2.35f, 1.0545f),
            new GlassVec2(1.0354999f, 0.71999997f), new GlassVec2(1.0354999f, 0.837f), new GlassVec2(1.0545f, 0.9444f), new GlassVec2(1.0545f, 0.92440003f),
            new GlassVec2(1.007f, 1.0528f), new GlassVec2(1.0354999f, 1.0989999f), new GlassVec2(1.007f, 1.2014f), new GlassVec2(1.007f, 1.7759999f),
            new GlassVec2(0.513f, 1.9218001f), new GlassVec2(1.045f, 2.215f), new GlassVec2(0.99749994f, 2.1766f), new GlassVec2(1.026f, 2.0895002f),
            new GlassVec2(0.94049996f, 2.1723f), new GlassVec2(0.97849995f, 1.1361f), new GlassVec2(0.9025f, 2.0523002f), new GlassVec2(1.0545f, 2.3362002f),
            new GlassVec2(1.0545f, 1.0545f),
        };

        public static GlassTierDefinition Get(int tier)
        {
            return Definitions[tier - 1];
        }
    }
}
