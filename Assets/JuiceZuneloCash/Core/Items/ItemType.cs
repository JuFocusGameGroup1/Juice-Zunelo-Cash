namespace JuiceZuneloCash.Core.Items
{
    /// <summary>道具共三种 (doc §三（五）).</summary>
    public enum ItemType
    {
        /// <summary>锤子可以敲掉单个元素.</summary>
        Hammer = 0,

        /// <summary>炸弹: 发射后碰撞到的元素被消除，本体暂留后范围爆炸.</summary>
        Bomb = 1,

        /// <summary>升级道具指定一个元素直接升一级.</summary>
        Upgrade = 2,
    }

    public static class ItemTypes
    {
        public static readonly ItemType[] All = { ItemType.Hammer, ItemType.Bomb, ItemType.Upgrade };

        public static int Count => All.Length;
    }
}
