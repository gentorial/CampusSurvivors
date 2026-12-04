namespace Campus
{
    /// <summary>
    /// 商店系统已经整体删除，这里只保留仍被用到的三个枚举：
    ///   · ShopRarity  —— 配件稀有度（卡片配色、掉落权重）
    ///   · TrinketStat —— 圣遗物 / 饰品的属性类型
    ///   · ShopItemKind —— 历史遗留，保留给旧数据引用，不再产生商店条目
    /// </summary>
    public enum ShopItemKind
    {
        Weapon = 0,
        Part = 1,
        Trinket = 2,
    }

    public enum ShopRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3,
    }

    public enum TrinketStat
    {
        MaxHealth = 0,
        MaxHealthPct = 1,
        Defense = 2,
        MoveSpeed = 3,
        Attack = 4,
        AttackPct = 5,
        AttackSpeed = 6,
        CooldownReduction = 7,
        CritChance = 8,
        CritDamage = 9,
        PhysicalDamage = 10,
        ElementalDamage = 11,
        StatusTrigger = 12,
        PickupRadius = 13,
        HealOnHit = 14,
        XpGain = 15,
        BonusXpPerKill = 16,
        Luck = 17,
    }
}
