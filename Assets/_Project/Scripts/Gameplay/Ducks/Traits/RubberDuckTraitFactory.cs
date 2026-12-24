namespace Rubber.Gameplay.Ducks.Traits
{
    public static class RubberDuckTraitFactory
    {
        public static IRubberDuckTrait Create(RubberDuckTraitType type)
        {
            return type switch
            {
                RubberDuckTraitType.None => null,
                RubberDuckTraitType.Test => new TestDuckTrait(),
                RubberDuckTraitType.Knife => new KnifeTrait(),
                RubberDuckTraitType.Gun => new GunTrait(),
                RubberDuckTraitType.RubberChicken => new ChickenTrait(),
                RubberDuckTraitType.Balloon => new BalloonTrait(),
                RubberDuckTraitType.Ice => new IceTrait(),
                RubberDuckTraitType.Diver => new DiverTrait(),
                RubberDuckTraitType.WallAttachment => new WallTrait(),
                RubberDuckTraitType.Hover => new HoverTrait(),
                RubberDuckTraitType.Aura => new AuraTrait(),
                RubberDuckTraitType.Steam => new SteamTrait(),
                _ => null
            };
        }
    }
}
