// Generated from tier_definitions.json and GlassTierCatalogNew (path_id 10808, ownArt measured footprints & measuredPairContact).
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
        public bool MeasuredBaked;
        public float MeasuredBodyRadius;
        public float MeasuredRimRadius;
        public GlassVec2 MeasuredFootShift;
        public float MeasuredFootDepth;
        public float MeasuredEdgeReach;
    }

    public static class GlassTierCatalog
    {
        public const int PairContactTiers = 17;
        public const bool OwnArtFootprints = true;

        public static readonly GlassVec2[] MeasuredPairContact = new GlassVec2[289]
        {
            new GlassVec2(0.7482909f, 0.7205091f), new GlassVec2(0.7434909f, 0.81909084f), new GlassVec2(0.7194909f, 1.0087637f), new GlassVec2(0.72909087f, 1.1503725f),
            new GlassVec2(0.7194909f, 1.2282182f), new GlassVec2(0.7386909f, 0.9755454f), new GlassVec2(0.72909087f, 1.3602545f), new GlassVec2(0.7242909f, 1.591927f),
            new GlassVec2(0.7242909f, 1.1131818f), new GlassVec2(0.6618909f, 1.1781818f), new GlassVec2(0.7434909f, 2.0145364f), new GlassVec2(0.7482909f, 1.9674366f),
            new GlassVec2(0.7482909f, 2.2153456f), new GlassVec2(0.6570909f, 1.1882362f), new GlassVec2(0.7194909f, 2.0161817f), new GlassVec2(0.7482909f, 2.35f),
            new GlassVec2(0.7338909f, 1.0545f), new GlassVec2(0.82250905f, 0.7205091f), new GlassVec2(0.82250905f, 0.81909084f), new GlassVec2(0.81170905f, 1.0087637f),
            new GlassVec2(0.817109f, 1.1584727f), new GlassVec2(0.76850903f, 1.2546183f), new GlassVec2(0.76850903f, 1.0109453f), new GlassVec2(0.77390903f, 1.3864546f),
            new GlassVec2(0.76850903f, 1.6191272f), new GlassVec2(0.741509f, 1.1715819f), new GlassVec2(0.752309f, 1.1781818f), new GlassVec2(0.77930903f, 2.0302365f),
            new GlassVec2(0.82250905f, 1.9674366f), new GlassVec2(0.80630904f, 2.2153456f), new GlassVec2(0.76850903f, 1.1725363f), new GlassVec2(0.76850903f, 2.047582f),
            new GlassVec2(0.82250905f, 2.35f), new GlassVec2(0.82250905f, 1.0545f), new GlassVec2(1.0108364f, 0.7157091f), new GlassVec2(1.0108364f, 0.81909084f),
            new GlassVec2(1.0108364f, 1.0087637f), new GlassVec2(1.0108364f, 1.1584727f), new GlassVec2(0.86123633f, 1.2898182f), new GlassVec2(0.85443634f, 1.0463455f),
            new GlassVec2(0.8680363f, 1.4257545f), new GlassVec2(0.85443634f, 1.6599271f), new GlassVec2(0.9836364f, 1.0985819f), new GlassVec2(0.9564364f, 1.1631818f),
            new GlassVec2(0.91563636f, 2.0145364f), new GlassVec2(1.0108364f, 1.9674366f), new GlassVec2(1.0108364f, 2.1525457f), new GlassVec2(0.9632364f, 1.1725363f),
            new GlassVec2(0.85443634f, 2.1260817f), new GlassVec2(1.0108364f, 2.35f), new GlassVec2(1.0108364f, 1.0545f), new GlassVec2(1.1419272f, 0.7157091f),
            new GlassVec2(1.1500273f, 0.81369084f), new GlassVec2(1.1500273f, 1.0087637f), new GlassVec2(1.1500273f, 1.1584727f), new GlassVec2(1.0123272f, 1.3074182f),
            new GlassVec2(0.93942726f, 1.2469454f), new GlassVec2(1.0285273f, 1.4388546f), new GlassVec2(1.0285273f, 1.6599271f), new GlassVec2(0.96372724f, 1.3029817f),
            new GlassVec2(0.97992724f, 1.2831818f), new GlassVec2(1.0609273f, 2.0302365f), new GlassVec2(1.1500273f, 1.9674366f), new GlassVec2(1.0933272f, 2.2153456f),
            new GlassVec2(0.96372724f, 1.3295363f), new GlassVec2(1.0042273f, 2.1731818f), new GlassVec2(1.1500273f, 2.35f), new GlassVec2(1.1500273f, 1.0545f),
            new GlassVec2(1.2357818f, 0.7061091f), new GlassVec2(1.2709818f, 0.7596908f), new GlassVec2(1.2973818f, 0.83876365f), new GlassVec2(1.3237817f, 0.9964726f),
            new GlassVec2(1.3237817f, 1.3074182f), new GlassVec2(1.3061818f, 1.2587454f), new GlassVec2(1.3149818f, 1.4388546f), new GlassVec2(1.3237817f, 1.6735271f),
            new GlassVec2(1.3149818f, 1.3029817f), new GlassVec2(1.3149818f, 1.3131818f), new GlassVec2(1.3237817f, 2.0459366f), new GlassVec2(1.3237817f, 1.9674366f),
            new GlassVec2(1.2973818f, 2.1839457f), new GlassVec2(1.3149818f, 1.3452363f), new GlassVec2(1.3149818f, 2.1888816f), new GlassVec2(1.2621818f, 2.3243818f),
            new GlassVec2(1.1741818f, 0.85499996f), new GlassVec2(1.0186546f, 0.69650906f), new GlassVec2(1.0422546f, 0.7596908f), new GlassVec2(1.0776546f, 0.8319636f),
            new GlassVec2(1.4316546f, 0.8506726f), new GlassVec2(1.3608545f, 1.2722182f), new GlassVec2(1.4552546f, 1.4003454f), new GlassVec2(1.3726547f, 1.3864546f),
            new GlassVec2(1.3490546f, 1.6327271f), new GlassVec2(1.4316546f, 1.4635818f), new GlassVec2(1.4552546f, 1.5231818f), new GlassVec2(1.3608545f, 1.9674366f),
            new GlassVec2(1.3844546f, 1.9203366f), new GlassVec2(1.4198545f, 2.1839457f), new GlassVec2(1.4434545f, 1.5964363f), new GlassVec2(1.3962545f, 2.1888816f),
            new GlassVec2(1.0186546f, 2.340082f), new GlassVec2(0.88885456f, 0.988f), new GlassVec2(1.3907454f, 0.69650906f), new GlassVec2(1.4431455f, 0.7380909f),
            new GlassVec2(1.4562454f, 0.83876365f), new GlassVec2(1.4955454f, 0.9964726f), new GlassVec2(1.5086454f, 1.3074182f), new GlassVec2(1.4693453f, 1.3059454f),
            new GlassVec2(1.4955454f, 1.4388546f), new GlassVec2(1.5086454f, 1.6735271f), new GlassVec2(1.3383454f, 1.5365818f), new GlassVec2(1.3383454f, 1.6731818f),
            new GlassVec2(1.5086454f, 2.0459366f), new GlassVec2(1.5086454f, 1.9674366f), new GlassVec2(1.4824454f, 2.1682456f), new GlassVec2(1.3383454f, 1.7691363f),
            new GlassVec2(1.5086454f, 2.1888816f), new GlassVec2(1.4562454f, 2.277282f), new GlassVec2(1.2990453f, 0.8645f), new GlassVec2(1.6176728f, 0.69650906f),
            new GlassVec2(1.6448728f, 0.7488908f), new GlassVec2(1.6584729f, 0.84556365f), new GlassVec2(1.6856729f, 1.0045725f), new GlassVec2(1.6992729f, 1.3074182f),
            new GlassVec2(1.6448728f, 1.3295454f), new GlassVec2(1.6992729f, 1.4257545f), new GlassVec2(1.6992729f, 1.6735271f), new GlassVec2(1.6448728f, 1.3467818f),
            new GlassVec2(1.5904728f, 1.4331819f), new GlassVec2(1.6992729f, 2.0459366f), new GlassVec2(1.6992729f, 1.9674366f), new GlassVec2(1.6448728f, 2.1996458f),
            new GlassVec2(1.5496728f, 1.5179362f), new GlassVec2(1.6992729f, 2.1888816f), new GlassVec2(1.6176728f, 2.340082f), new GlassVec2(1.5088727f, 0.9025f),
            new GlassVec2(1.1352181f, 0.66290915f), new GlassVec2(1.1352181f, 0.7650908f), new GlassVec2(1.1206181f, 0.97476363f), new GlassVec2(1.4272181f, 0.8506726f),
            new GlassVec2(1.3542181f, 1.2810183f), new GlassVec2(1.4856182f, 1.3885454f), new GlassVec2(1.5878181f, 1.2292546f), new GlassVec2(1.3542181f, 1.6327271f),
            new GlassVec2(1.5878181f, 1.5511818f), new GlassVec2(1.5732182f, 1.7031817f), new GlassVec2(1.2958182f, 2.0302365f), new GlassVec2(1.3542181f, 1.9360365f),
            new GlassVec2(1.5732182f, 2.0897455f), new GlassVec2(1.5878181f, 1.8005363f), new GlassVec2(1.3688182f, 2.2045817f), new GlassVec2(1.5878181f, 2.340082f),
            new GlassVec2(1.1060182f, 0.99749994f), new GlassVec2(1.1768181f, 0.6581091f), new GlassVec2(1.1768181f, 0.7596908f), new GlassVec2(1.1468182f, 0.97476363f),
            new GlassVec2(1.506818f, 0.8506726f), new GlassVec2(1.401818f, 1.2810183f), new GlassVec2(1.5968182f, 1.3885454f), new GlassVec2(1.761818f, 1.2161546f),
            new GlassVec2(1.4618181f, 1.5783272f), new GlassVec2(1.7918181f, 1.5219818f), new GlassVec2(1.8068181f, 1.7181817f), new GlassVec2(1.3568181f, 2.0145364f),
            new GlassVec2(1.4168181f, 1.9360365f), new GlassVec2(1.7318181f, 2.0897455f), new GlassVec2(1.8068181f, 1.8319364f), new GlassVec2(1.5218182f, 2.1417818f),
            new GlassVec2(1.8068181f, 2.35f), new GlassVec2(1.1468182f, 0.97849995f), new GlassVec2(2.5384636f, 0.6821091f), new GlassVec2(2.5698636f, 0.7488908f),
            new GlassVec2(2.6640635f, 0.7979637f), new GlassVec2(2.7111635f, 0.97217256f), new GlassVec2(2.7425635f, 1.3074182f), new GlassVec2(2.7425635f, 1.3767453f),
            new GlassVec2(2.7425635f, 1.4388546f), new GlassVec2(2.7425635f, 1.6599271f), new GlassVec2(2.7425635f, 1.3905818f), new GlassVec2(2.7111635f, 1.4781818f),
            new GlassVec2(2.7268636f, 2.0302365f), new GlassVec2(2.7425635f, 1.9517365f), new GlassVec2(2.7582636f, 2.1839457f), new GlassVec2(2.6954634f, 1.5493362f),
            new GlassVec2(2.7582636f, 2.2045817f), new GlassVec2(2.6012638f, 2.277282f), new GlassVec2(2.4442635f, 0.817f), new GlassVec2(2.7268636f, 0.7157091f),
            new GlassVec2(2.7111635f, 0.80829084f), new GlassVec2(2.6954634f, 0.95436364f), new GlassVec2(2.6954634f, 1.1098726f), new GlassVec2(2.7268636f, 1.2986182f),
            new GlassVec2(2.6169636f, 1.2705454f), new GlassVec2(2.7268636f, 1.4388546f), new GlassVec2(2.7268636f, 1.6599271f), new GlassVec2(2.6954634f, 1.2737818f),
            new GlassVec2(2.6797636f, 1.2831818f), new GlassVec2(2.7268636f, 2.0459366f), new GlassVec2(2.7268636f, 1.9674366f), new GlassVec2(2.7268636f, 2.2153456f),
            new GlassVec2(2.6483636f, 1.3295363f), new GlassVec2(2.7111635f, 2.1731818f), new GlassVec2(2.7268636f, 2.35f), new GlassVec2(2.6640635f, 1.0354999f),
            new GlassVec2(2.2748547f, 0.7157091f), new GlassVec2(2.2748547f, 0.79749084f), new GlassVec2(2.2591546f, 0.9407636f), new GlassVec2(2.2591546f, 1.0936726f),
            new GlassVec2(2.2591546f, 1.2898182f), new GlassVec2(2.2748547f, 1.3767453f), new GlassVec2(2.2434545f, 1.4388546f), new GlassVec2(2.2748547f, 1.6191272f),
            new GlassVec2(2.2120545f, 1.5365818f), new GlassVec2(2.2120545f, 1.6581818f), new GlassVec2(2.2748547f, 2.0302365f), new GlassVec2(2.2748547f, 1.9674366f),
            new GlassVec2(2.2748547f, 2.2153456f), new GlassVec2(2.2120545f, 1.7534363f), new GlassVec2(2.2748547f, 2.2045817f), new GlassVec2(2.2748547f, 2.35f),
            new GlassVec2(2.2277546f, 1.007f), new GlassVec2(1.1667637f, 0.66290915f), new GlassVec2(1.1667637f, 0.7650908f), new GlassVec2(1.1667637f, 0.95436364f),
            new GlassVec2(1.5592637f, 0.8506726f), new GlassVec2(1.4336637f, 1.2722182f), new GlassVec2(1.6691638f, 1.3767453f), new GlassVec2(1.8575637f, 1.2292546f),
            new GlassVec2(1.4964638f, 1.5783272f), new GlassVec2(1.8889637f, 1.5365818f), new GlassVec2(1.9046638f, 1.7181817f), new GlassVec2(1.4336637f, 1.9674366f),
            new GlassVec2(1.4650638f, 1.9203366f), new GlassVec2(1.8575637f, 2.0740457f), new GlassVec2(1.9046638f, 1.8319364f), new GlassVec2(1.9046638f, 1.8434819f),
            new GlassVec2(1.9046638f, 2.35f), new GlassVec2(1.1353638f, 0.99749994f), new GlassVec2(2.0972183f, 0.6821091f), new GlassVec2(2.1600182f, 0.71109086f),
            new GlassVec2(2.1600182f, 0.83876365f), new GlassVec2(2.2699182f, 0.9640726f), new GlassVec2(2.2699182f, 1.3074182f), new GlassVec2(2.2699182f, 1.3649454f),
            new GlassVec2(2.2699182f, 1.4257545f), new GlassVec2(2.2699182f, 1.6735271f), new GlassVec2(2.2699182f, 1.3759818f), new GlassVec2(2.2385182f, 1.4631819f),
            new GlassVec2(2.2699182f, 2.0459366f), new GlassVec2(2.2699182f, 1.9517365f), new GlassVec2(2.2699182f, 2.1839457f), new GlassVec2(2.2385182f, 1.5179362f),
            new GlassVec2(2.2699182f, 2.1888816f), new GlassVec2(2.1600182f, 2.277282f), new GlassVec2(1.9873183f, 0.8645f), new GlassVec2(2.35f, 0.7205091f),
            new GlassVec2(2.35f, 0.81909084f), new GlassVec2(2.35f, 1.0087637f), new GlassVec2(2.35f, 1.1584727f), new GlassVec2(2.35f, 1.3074182f),
            new GlassVec2(2.35f, 1.4003454f), new GlassVec2(2.35f, 1.4388546f), new GlassVec2(2.35f, 1.6735271f), new GlassVec2(2.307118f, 1.5219818f),
            new GlassVec2(2.307118f, 1.7181817f), new GlassVec2(2.35f, 2.0459366f), new GlassVec2(2.35f, 1.9674366f), new GlassVec2(2.35f, 2.2153456f),
            new GlassVec2(2.307118f, 1.8319364f), new GlassVec2(2.35f, 2.2045817f), new GlassVec2(2.35f, 2.35f), new GlassVec2(2.35f, 1.0545f),
            new GlassVec2(1.0545f, 0.7205091f), new GlassVec2(1.0545f, 0.81909084f), new GlassVec2(1.0545f, 1.0087637f), new GlassVec2(1.0545f, 1.1584727f),
            new GlassVec2(0.83599997f, 1.1666182f), new GlassVec2(0.95949996f, 0.8929454f), new GlassVec2(0.89299995f, 1.2554545f), new GlassVec2(0.8835f, 1.5103271f),
            new GlassVec2(0.99749994f, 1.0839819f), new GlassVec2(0.97849995f, 1.1331818f), new GlassVec2(0.99749994f, 1.9046365f), new GlassVec2(1.0545f, 1.9674366f),
            new GlassVec2(0.99749994f, 2.1839457f), new GlassVec2(0.988f, 1.1411363f), new GlassVec2(0.9025f, 1.8905817f), new GlassVec2(1.0545f, 2.35f),
            new GlassVec2(1.0545f, 1.0545f)
        };

        public static GlassVec2[] ActivePairContact => (OwnArtFootprints && MeasuredPairContact != null && MeasuredPairContact.Length == PairContactTiers * PairContactTiers)
            ? MeasuredPairContact
            : PairContact;

        public static readonly GlassTierDefinition[] Definitions = new GlassTierDefinition[17]
        {
            new GlassTierDefinition
            {
                Tier = 1, Heft = 0.53f, BodyRadius = 0.72f, RimRadius = 0.56f,
                FootShift = new GlassVec2(0.0f, -0.68f),
                FootDepth = 0.29f, FootDepthOverride = 0.0f, PackDepthScale = 1.0f,
                EdgeReach = 0.23f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 0.6636364f, MeasuredRimRadius = 0.5090909f,
                MeasuredFootShift = new GlassVec2(-0.009090909f, -0.6545455f), MeasuredFootDepth = 0.3090909f, MeasuredEdgeReach = 0.22727272f
            },
            new GlassTierDefinition
            {
                Tier = 2, Heft = 0.73f, BodyRadius = 0.81f, RimRadius = 0.65f,
                FootShift = new GlassVec2(0.0f, -0.73f),
                FootDepth = 0.36f, FootDepthOverride = 0.0f, PackDepthScale = 1.0f,
                EdgeReach = 0.26f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 0.74545455f, MeasuredRimRadius = 0.6f,
                MeasuredFootShift = new GlassVec2(0.009090909f, -0.75454545f), MeasuredFootDepth = 0.33636364f, MeasuredEdgeReach = 0.26363635f
            },
            new GlassTierDefinition
            {
                Tier = 3, Heft = 0.78f, BodyRadius = 0.88f, RimRadius = 0.73f,
                FootShift = new GlassVec2(0.04f, -1.0f),
                FootDepth = 0.35f, FootDepthOverride = 0.0f, PackDepthScale = 1.0f,
                EdgeReach = 0.33f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 0.9181818f, MeasuredRimRadius = 0.76363635f,
                MeasuredFootShift = new GlassVec2(0.036363635f, -0.9636364f), MeasuredFootDepth = 0.38181818f, MeasuredEdgeReach = 0.32727274f
            },
            new GlassTierDefinition
            {
                Tier = 4, Heft = 1.0f, BodyRadius = 0.95f, RimRadius = 0.76f,
                FootShift = new GlassVec2(-0.08f, -1.2f),
                FootDepth = 0.42f, FootDepthOverride = 0.0f, PackDepthScale = 1.0f,
                EdgeReach = 0.39f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.0363636f, MeasuredRimRadius = 0.8363636f,
                MeasuredFootShift = new GlassVec2(-0.07272727f, -1.190909f), MeasuredFootDepth = 0.4272727f, MeasuredEdgeReach = 0.39090908f
            },
            new GlassTierDefinition
            {
                Tier = 5, Heft = 1.08f, BodyRadius = 1.06f, RimRadius = 0.98f,
                FootShift = new GlassVec2(-0.1f, -1.36f),
                FootDepth = 0.4f, FootDepthOverride = 0.0f, PackDepthScale = 1.0f,
                EdgeReach = 0.0f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.1727272f, MeasuredRimRadius = 1.0818182f,
                MeasuredFootShift = new GlassVec2(-0.11818181f, -1.3454546f), MeasuredFootDepth = 0.4181818f, MeasuredEdgeReach = 0.0f
            },
            new GlassTierDefinition
            {
                Tier = 6, Heft = 1.3f, BodyRadius = 1.14f, RimRadius = 1.06f,
                FootShift = new GlassVec2(-0.14f, -1.94f),
                FootDepth = 0.45f, FootDepthOverride = 0.0f, PackDepthScale = 1.0f,
                EdgeReach = 0.0f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.2818182f, MeasuredRimRadius = 1.190909f,
                MeasuredFootShift = new GlassVec2(-0.14545454f, -1.9454546f), MeasuredFootDepth = 0.4272727f, MeasuredEdgeReach = 0.0f
            },
            new GlassTierDefinition
            {
                Tier = 7, Heft = 1.68f, BodyRadius = 1.28f, RimRadius = 1.06f,
                FootShift = new GlassVec2(-0.03f, -2.12f),
                FootDepth = 0.52f, FootDepthOverride = 0.0f, PackDepthScale = 1.0f,
                EdgeReach = 0.0f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.3272728f, MeasuredRimRadius = 1.1f,
                MeasuredFootShift = new GlassVec2(-0.05454545f, -2.1090908f), MeasuredFootDepth = 0.5272727f, MeasuredEdgeReach = 0.0f
            },
            new GlassTierDefinition
            {
                Tier = 8, Heft = 2.29f, BodyRadius = 1.7f, RimRadius = 1.52f,
                FootShift = new GlassVec2(0.28f, -2.2f),
                FootDepth = 0.52f, FootDepthOverride = 0.0f, PackDepthScale = 1.0f,
                EdgeReach = 0.0f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.5272727f, MeasuredRimRadius = 1.3727273f,
                MeasuredFootShift = new GlassVec2(0.27272728f, -2.2454545f), MeasuredFootDepth = 0.4909091f, MeasuredEdgeReach = 0.0f
            },
            new GlassTierDefinition
            {
                Tier = 9, Heft = 3.38f, BodyRadius = 1.83f, RimRadius = 1.39f,
                FootShift = new GlassVec2(-0.02f, -2.2f),
                FootDepth = 0.73f, FootDepthOverride = 0.0f, PackDepthScale = 0.7f,
                EdgeReach = 0.7f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.3909091f, MeasuredRimRadius = 1.0636363f,
                MeasuredFootShift = new GlassVec2(0.018181818f, -2.3909092f), MeasuredFootDepth = 0.5272727f, MeasuredEdgeReach = 0.0f
            },
            new GlassTierDefinition
            {
                Tier = 10, Heft = 6.64f, BodyRadius = 2.07f, RimRadius = 1.76f,
                FootShift = new GlassVec2(-0.47f, -2.15f),
                FootDepth = 0.85f, FootDepthOverride = 0.85f, PackDepthScale = 0.7f,
                EdgeReach = 0.72f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.5999999f, MeasuredRimRadius = 1.3636364f,
                MeasuredFootShift = new GlassVec2(-0.38181818f, -2.4636364f), MeasuredFootDepth = 0.6f, MeasuredEdgeReach = 0.0f
            },
            new GlassTierDefinition
            {
                Tier = 11, Heft = 7.2f, BodyRadius = 1.92f, RimRadius = 2.13f,
                FootShift = new GlassVec2(0.01f, -2.26f),
                FootDepth = 0.97f, FootDepthOverride = 0.0f, PackDepthScale = 0.7f,
                EdgeReach = 0.75f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.8999999f, MeasuredRimRadius = 2.1181817f,
                MeasuredFootShift = new GlassVec2(-0.13636364f, -2.590909f), MeasuredFootDepth = 0.6272727f, MeasuredEdgeReach = 0.0f
            },
            new GlassTierDefinition
            {
                Tier = 12, Heft = 7.2f, BodyRadius = 1.68f, RimRadius = 1.87f,
                FootShift = new GlassVec2(-0.03f, -2.07f),
                FootDepth = 1.1f, FootDepthOverride = 0.0f, PackDepthScale = 0.7f,
                EdgeReach = 0.75f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.8636363f, MeasuredRimRadius = 2.0636363f,
                MeasuredFootShift = new GlassVec2(-0.13636364f, -2.1545453f), MeasuredFootDepth = 1.0090909f, MeasuredEdgeReach = 0.75454545f
            },
            new GlassTierDefinition
            {
                Tier = 13, Heft = 7.2f, BodyRadius = 1.87f, RimRadius = 2.07f,
                FootShift = new GlassVec2(-0.01f, -2.32f),
                FootDepth = 0.89f, FootDepthOverride = 0.0f, PackDepthScale = 0.7f,
                EdgeReach = 0.75f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.7818182f, MeasuredRimRadius = 1.9727273f,
                MeasuredFootShift = new GlassVec2(-0.045454547f, -2.0454545f), MeasuredFootDepth = 1.1272727f, MeasuredEdgeReach = 0.75454545f
            },
            new GlassTierDefinition
            {
                Tier = 14, Heft = 7.2f, BodyRadius = 1.67f, RimRadius = 1.86f,
                FootShift = new GlassVec2(-0.01f, -2.62f),
                FootDepth = 0.6f, FootDepthOverride = 0.0f, PackDepthScale = 0.7f,
                EdgeReach = 0.0f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.4818182f, MeasuredRimRadius = 1.6454544f,
                MeasuredFootShift = new GlassVec2(-0.036363635f, -2.6363637f), MeasuredFootDepth = 0.6f, MeasuredEdgeReach = 0.0f
            },
            new GlassTierDefinition
            {
                Tier = 15, Heft = 7.2f, BodyRadius = 1.85f, RimRadius = 2.05f,
                FootShift = new GlassVec2(-0.13f, -2.48f),
                FootDepth = 0.72f, FootDepthOverride = 0.0f, PackDepthScale = 0.7f,
                EdgeReach = 0.0f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.7727273f, MeasuredRimRadius = 1.9727273f,
                MeasuredFootShift = new GlassVec2(-0.18181819f, -2.418182f), MeasuredFootDepth = 0.75454545f, MeasuredEdgeReach = 0.0f
            },
            new GlassTierDefinition
            {
                Tier = 16, Heft = 7.2f, BodyRadius = 1.86f, RimRadius = 2.07f,
                FootShift = new GlassVec2(-0.27f, -1.93f),
                FootDepth = 1.32f, FootDepthOverride = 0.0f, PackDepthScale = 0.7f,
                EdgeReach = 0.75f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 1.8636363f, MeasuredRimRadius = 2.0727272f,
                MeasuredFootShift = new GlassVec2(-0.28181818f, -1.9909091f), MeasuredFootDepth = 1.2545455f, MeasuredEdgeReach = 0.75454545f
            },
            new GlassTierDefinition
            {
                Tier = 17, Heft = 1.6f, BodyRadius = 0.95f, RimRadius = 0.9f,
                FootShift = new GlassVec2(-0.0f, -0.94000006f),
                FootDepth = 0.42f, FootDepthOverride = 0.0f, PackDepthScale = 1.0f,
                EdgeReach = 0.26f, FarReach = 0f,
                MeasuredBaked = true, MeasuredBodyRadius = 0.95f, MeasuredRimRadius = 0.9f,
                MeasuredFootShift = new GlassVec2(0.0f, -0.96000004f), MeasuredFootDepth = 0.4f, MeasuredEdgeReach = 0.26f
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
