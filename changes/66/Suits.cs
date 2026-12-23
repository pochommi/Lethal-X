using UnityEngine;using ModelReplacement; namespace CelestiX.Wardrobe { public sealed partial class Wardrobe { static void Register(){
ModelReplacementAPI.RegisterSuitModelReplacement("ASTRA",typeof(Suit0));
ModelReplacementAPI.RegisterSuitModelReplacement("BREACH",typeof(Suit1));
ModelReplacementAPI.RegisterSuitModelReplacement("BRIMSTONE",typeof(Suit2));
ModelReplacementAPI.RegisterSuitModelReplacement("CHAMBER",typeof(Suit3));
ModelReplacementAPI.RegisterSuitModelReplacement("CLOVE",typeof(Suit4));
ModelReplacementAPI.RegisterSuitModelReplacement("CYPHER",typeof(Suit5));
ModelReplacementAPI.RegisterSuitModelReplacement("DEADLOCK",typeof(Suit6));
ModelReplacementAPI.RegisterSuitModelReplacement("FADE",typeof(Suit7));
ModelReplacementAPI.RegisterSuitModelReplacement("GEKKO",typeof(Suit8));
ModelReplacementAPI.RegisterSuitModelReplacement("HARBOR",typeof(Suit9));
ModelReplacementAPI.RegisterSuitModelReplacement("ISO",typeof(Suit10));
ModelReplacementAPI.RegisterSuitModelReplacement("JETT",typeof(Suit11));
ModelReplacementAPI.RegisterSuitModelReplacement("KAYO",typeof(Suit12));
ModelReplacementAPI.RegisterSuitModelReplacement("KILLJOY",typeof(Suit13));
ModelReplacementAPI.RegisterSuitModelReplacement("NEON",typeof(Suit14));
ModelReplacementAPI.RegisterSuitModelReplacement("OMEN",typeof(Suit15));
ModelReplacementAPI.RegisterSuitModelReplacement("PHOENIX",typeof(Suit16));
ModelReplacementAPI.RegisterSuitModelReplacement("RAZE",typeof(Suit17));
ModelReplacementAPI.RegisterSuitModelReplacement("REYNA",typeof(Suit18));
ModelReplacementAPI.RegisterSuitModelReplacement("SAGE",typeof(Suit19));
ModelReplacementAPI.RegisterSuitModelReplacement("SKYE",typeof(Suit20));
ModelReplacementAPI.RegisterSuitModelReplacement("SOVA",typeof(Suit21));
ModelReplacementAPI.RegisterSuitModelReplacement("VIPER",typeof(Suit22));
ModelReplacementAPI.RegisterSuitModelReplacement("VYSE",typeof(Suit23));
ModelReplacementAPI.RegisterSuitModelReplacement("WINGMAN",typeof(Suit24));
ModelReplacementAPI.RegisterSuitModelReplacement("YORU",typeof(Suit25));
ModelReplacementAPI.RegisterSuitModelReplacement("don",typeof(Suit26));
ModelReplacementAPI.RegisterSuitModelReplacement("NakedSnake",typeof(Suit27));
ModelReplacementAPI.RegisterSuitModelReplacement("Bridget",typeof(Suit28));
ModelReplacementAPI.RegisterSuitModelReplacement("Elphelt",typeof(Suit29));
ModelReplacementAPI.RegisterSuitModelReplacement("Jacko",typeof(Suit30));
ModelReplacementAPI.RegisterSuitModelReplacement("May",typeof(Suit31));
ModelReplacementAPI.RegisterSuitModelReplacement("Boothill",typeof(Suit32));
}}
public sealed class Suit0:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(0,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/astra.prefab");}
public sealed class Suit1:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(1,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/breach.prefab");}
public sealed class Suit2:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(2,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/brimstone.prefab");}
public sealed class Suit3:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(3,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/chamber.prefab");}
public sealed class Suit4:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(4,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/clove.prefab");}
public sealed class Suit5:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(5,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/cypher.prefab");}
public sealed class Suit6:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(6,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/deadlock.prefab");}
public sealed class Suit7:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(7,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/fade.prefab");}
public sealed class Suit8:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(8,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/gekko.prefab");}
public sealed class Suit9:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(9,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/harbor.prefab");}
public sealed class Suit10:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(10,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/iso.prefab");}
public sealed class Suit11:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(11,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/jett.prefab");}
public sealed class Suit12:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(12,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/kayo.prefab");}
public sealed class Suit13:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(13,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/killjoy.prefab");}
public sealed class Suit14:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(14,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/neon.prefab");}
public sealed class Suit15:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(15,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/omen.prefab");}
public sealed class Suit16:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(16,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/phoenix.prefab");}
public sealed class Suit17:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(17,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/raze.prefab");}
public sealed class Suit18:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(18,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/reyna.prefab");}
public sealed class Suit19:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(19,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/sage.prefab");}
public sealed class Suit20:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(20,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/skye.prefab");}
public sealed class Suit21:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(21,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/sova.prefab");}
public sealed class Suit22:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(22,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/viper.prefab");}
public sealed class Suit23:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(23,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/vyse.prefab");}
public sealed class Suit24:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(24,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/wingman.prefab");}
public sealed class Suit25:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(25,"astrodart-VALORANT_AGENTS",8100UL,"assets/modelreplacementsdk/assetstobuild/yoru.prefab");}
public sealed class Suit26:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(26,"Karmelkolo-Don_Quixote",6640UL,"assets/modelreplacementsdk/assetstobuild/don.prefab");}
public sealed class Suit27:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(27,"MichaelHaters-NakedSnake_AKA_BigBoss_Model_Replacement",4740UL,"assets/modelreplacementsdk/assetstobuild/bigboss.prefab");}
public sealed class Suit28:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(28,"Muddii-GuiltyGearCharacters",6032UL,"assets/modelreplacementsdk/assetstobuild/bridget.prefab");}
public sealed class Suit29:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(29,"Muddii-GuiltyGearCharacters",6032UL,"assets/modelreplacementsdk/assetstobuild/elphelt.prefab");}
public sealed class Suit30:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(30,"Muddii-GuiltyGearCharacters",6032UL,"assets/modelreplacementsdk/assetstobuild/jacko.prefab");}
public sealed class Suit31:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(31,"Muddii-GuiltyGearCharacters",6032UL,"assets/modelreplacementsdk/assetstobuild/maymodel4.prefab");}
public sealed class Suit32:BodyReplacementBase{ protected override GameObject LoadAssetsAndReturnModel()=>Wardrobe.Get(32,"vampy-BoothillPlayerModel",6736UL,"assets/modelreplacementsdk/assetstobuild/bootycheeks.prefab");}
}
