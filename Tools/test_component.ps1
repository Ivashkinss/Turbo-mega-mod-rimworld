param([Parameter(Mandatory=$true)][ValidateSet('InstituteRelay','FactionEvents','VehicleRaid','ColonyRanks','WorldTrafficInteraction','VehicleFrameworkProbe','TextureExport','FactionApparel','SignatureGear','Equipment','Legendary','SupernaturalGenes','StoryContent','StoryHotel','StoryStages','OutpostCaravan','StoryEngine','FactionHierarchy','OutpostTab','ComponentErrorsSweep','HotelVisit','ColonyRoles','LeviathanXenotype','GhoulXenotype','SuperMutantXenotype','GreenhouseRoof','AngelXenotype','DemonXenotype','MinutemenHunters','HeroRegistry','OutpostShipment','OutpostMaps','OutpostCalendar','Outposts','WorldTraffic','FriendlyVisit','RegionalWorld','ClinicAdmissionAcceptance','VisitorServiceAcceptance','OrdinaryPurse','OpeningVisit','FactionRansomPolicy','ServiceReadiness','RestaurantMenu','FactionRansom','PawnOverview','WorkContract','Housekeeping','AreaCacheBaseline','AreaCache','Addiction','Pricing','GeneticSupply','Hemogen','Deathrest','Outdoor','Vip','Dossier','Wholesale','SalesDelivery','Sales','Recruit','ClinicGuest','Company','ComplexLayout','Clinic','Complex','Restaurant','Hospitality','Farming','Harmony','VanillaExpandedFramework','MapPreview','CharacterEditor','MeleeAnimation','HugsLib','AdaptiveStorage','RealisticRooms','AlmostThere','DevInYourLanguage','SnapOut','CommonSense','RunAndGun','SimpleSidearms','PickUpAndHaul','NiceBillTab','MorePlanning','ShowMeYourHands','UsefulMarks','DynamicTradeInterface','FSharpCore','WallsAreSolid','XmlExtensions')][string]$Component, [switch]$OriginalActive, [switch]$FullSet, [int]$TimeoutSeconds = 240, [switch]$WithNiceBillTab, [switch]$WithWallsAreSolid, [switch]$WithRunAndGun, [switch]$WithHands, [switch]$WithCoreRegression, [switch]$UseBuiltAssembly, [switch]$CompileProbeOnly)
$ErrorActionPreference = 'Stop'
$projectPath = Split-Path -Parent $PSScriptRoot
$gamePath = Split-Path -Parent (Split-Path -Parent $projectPath)
$definition = switch ($Component) {
'ColonyRanks' { @{ folder=''; id='turbomegamod.colony.ranks'; dll='Assemblies\TurboMegaMod.dll'; source='InGameColonyRanksProbe.cs'; flag='-tmm-colony-ranks-probe'; report='ColonyRanksProbe.json'; ui='ColonyRanksUiProbe.json'; key='colonyRanks'; prefix='ColonyRanks' } }
'WorldTrafficInteraction' { @{ folder=''; id='turbomegamod.world.traffic.interaction'; dll='Assemblies\TurboMegaMod.dll'; source='InGameWorldTrafficInteractionProbe.cs'; flag='-tmm-traffic-interaction-probe'; report='WorldTrafficInteractionProbe.json'; ui='WorldTrafficInteractionUiProbe.json'; key='worldTrafficInteraction'; prefix='WorldTrafficInteraction' } }
'InstituteRelay' { @{ folder=''; id='turbomegamod.institute.relay'; dll='Assemblies\TurboMegaMod.dll'; source='InGameInstituteRelayProbe.cs'; flag='-tmm-institute-relay-probe'; report='InstituteRelayProbe.json'; ui='InstituteRelayUiProbe.json'; key='instituteRelay'; prefix='InstituteRelay' } }
'FactionEvents' { @{ folder=''; id='turbomegamod.faction.events'; dll='Assemblies\TurboMegaMod.dll'; source='InGameFactionEventsProbe.cs'; flag='-tmm-faction-events-probe'; report='FactionEventsProbe.json'; ui='FactionEventsUiProbe.json'; key='factionEvents'; prefix='FactionEvents' } }
'VehicleRaid' { @{ folder=''; id='turbomegamod.vehicle.raid'; dll='Assemblies\TurboMegaMod.dll'; source='InGameVehicleRaidProbe.cs'; flag='-tmm-vehicle-raid-probe'; report='VehicleRaidProbe.json'; ui='VehicleRaidUiProbe.json'; key='vehicleRaid'; prefix='VehicleRaid' } }
'VehicleFrameworkProbe' { @{ folder=''; id='turbomegamod.vehicle.framework'; dll='Assemblies\TurboMegaMod.dll'; source='InGameVehicleFrameworkProbe.cs'; flag='-tmm-vehicle-framework-probe'; report='VehicleFrameworkProbe.json'; ui='VehicleFrameworkUiProbe.json'; key='vehicleFramework'; prefix='VehicleFramework' } }
'TextureExport' { @{ folder=''; id='turbomegamod.texture.export'; dll='Assemblies\TurboMegaMod.dll'; source='InGameTextureExportProbe.cs'; flag='-tmm-texture-export'; report='TextureExportProbe.json'; ui='TextureExportUiProbe.json'; key='textureExport'; prefix='TextureExport' } }
'FactionApparel' { @{ folder=''; id='turbomegamod.faction.apparel'; dll='Assemblies\TurboMegaMod.dll'; source='InGameFactionApparelProbe.cs'; flag=@('-tmm-faction-apparel-probe','-tmm-story-test'); report='FactionApparelProbe.json'; ui='FactionApparelUiProbe.json'; key='factionApparel'; prefix='FactionApparel' } }
'SignatureGear' { @{ folder=''; id='turbomegamod.signature.gear'; dll='Assemblies\TurboMegaMod.dll'; source='InGameSignatureGearProbe.cs'; flag='-tmm-signature-gear-probe'; report='SignatureGearProbe.json'; ui='SignatureGearUiProbe.json'; key='signatureGear'; prefix='SignatureGear' } }
'Equipment' { @{ folder=''; id='turbomegamod.equipment'; dll='Assemblies\TurboMegaMod.dll'; source='InGameEquipmentProbe.cs'; flag='-tmm-equipment-probe'; report='EquipmentProbe.json'; ui='EquipmentUiProbe.json'; key='equipment'; prefix='Equipment' } }
    'Legendary' { @{ folder=''; id='turbomegamod.legendary'; dll='Assemblies\TurboMegaMod.dll'; source='InGameLegendaryProbe.cs'; flag='-tmm-legendary-probe'; report='LegendaryProbe.json'; ui='LegendaryUiProbe.json'; key='legendary'; prefix='Legendary' } }
    'SupernaturalGenes' { @{ folder=''; id='turbomegamod.supernatural.genes'; dll='Assemblies\TurboMegaMod.dll'; source='InGameSupernaturalGenesProbe.cs'; flag='-tmm-supergenes-probe'; report='SupernaturalGenesProbe.json'; ui='SupernaturalGenesUiProbe.json'; key='supernaturalGenes'; prefix='SupernaturalGenes' } }
    'StoryContent' { @{ folder=''; id='turbomegamod.story.content'; dll='Assemblies\TurboMegaMod.dll'; source='InGameStoryEngineProbe.cs'; flag=@('-tmm-story-content-probe','-tmm-story-test'); report='StoryContentProbe.json'; ui='StoryContentUiProbe.json'; key='storyContent'; prefix='StoryContent' } }
    'StoryHotel' { @{ folder=''; id='turbomegamod.story.hotel'; dll='Assemblies\TurboMegaMod.dll'; source='InGameStoryHotelProbe.cs'; flag=@('-tmm-story-hotel-probe','-tmm-story-test'); report='StoryHotelProbe.json'; ui='StoryHotelUiProbe.json'; key='storyHotel'; prefix='StoryHotel' } }
    'StoryStages' { @{ folder=''; id='turbomegamod.story.stages'; dll='Assemblies\TurboMegaMod.dll'; source='InGameStoryStagesProbe.cs'; flag=@('-tmm-story-stages-probe','-tmm-story-test'); report='StoryStagesProbe.json'; ui='StoryStagesUiProbe.json'; key='storyStages'; prefix='StoryStages' } }
    'OutpostCaravan' { @{ folder=''; id='turbomegamod.outpost.caravan'; dll='Assemblies\TurboMegaMod.dll'; source='InGameOutpostCaravanProbe.cs'; flag=@('-tmm-outpost-caravan-probe','-tmm-story-test'); report='OutpostCaravanProbe.json'; ui='OutpostCaravanUiProbe.json'; key='outpostCaravan'; prefix='OutpostCaravan' } }
    'FactionHierarchy' { @{ folder=''; id='turbomegamod.faction.hierarchy'; dll='Assemblies\TurboMegaMod.dll'; source='InGameFactionHierarchyProbe.cs'; flag='-tmm-faction-hierarchy-probe'; report='FactionHierarchyProbe.json'; ui='FactionHierarchyUiProbe.json'; key='factionHierarchy'; prefix='FactionHierarchy' } }
    'OutpostTab' { @{ folder=''; id='turbomegamod.outpost.tab'; dll='Assemblies\TurboMegaMod.dll'; source='InGameOutpostTabProbe.cs'; flag='-tmm-outpost-tab-probe'; report='OutpostTabProbe.json'; ui='OutpostTabUiProbe.json'; key='outpostTab'; prefix='OutpostTab' } }
    'ComponentErrorsSweep' { @{ folder=''; id='turbomegamod.component.errors.sweep'; dll='Assemblies\TurboMegaMod.dll'; source='InGameComponentErrorsSweepProbe.cs'; flag='-tmm-component-errors-sweep-probe'; report='ComponentErrorsSweepProbe.json'; ui='ComponentErrorsSweepUiProbe.json'; key='componentErrorsSweep'; prefix='ComponentErrorsSweep' } }
    'MinutemenHunters' { @{ folder=''; id='turbomegamod.minutemen.hunters'; dll='Assemblies\TurboMegaMod.dll'; source='InGameMinutemenHuntersProbe.cs'; flag='-tmm-minutemen-hunters-probe'; report='MinutemenHuntersProbe.json'; ui='MinutemenHuntersUiProbe.json'; key='minutemenHunters'; prefix='MinutemenHunters' } }
    'OutpostMaps' { @{ folder=''; id='turbomegamod.outpost.maps'; dll='Assemblies\TurboMegaMod.dll'; source='InGameOutpostMapsProbe.cs'; flag='-tmm-outpost-maps-probe'; report='OutpostMapsProbe.json'; ui='OutpostMapsUiProbe.json'; key='outpostMaps'; prefix='OutpostMaps' } }
    'GreenhouseRoof' { @{ folder=''; id='turbomegamod.greenhouse.roof'; dll='Assemblies\TurboMegaMod.dll'; source='InGameGreenhouseRoofProbe.cs'; flag='-tmm-greenhouse-roof-probe'; report='GreenhouseRoofProbe.json'; ui='GreenhouseRoofUiProbe.json'; key='greenhouseRoof'; prefix='GreenhouseRoof' } }
    'SuperMutantXenotype' { @{ folder=''; id='turbomegamod.supermutant.xenotype'; dll='Assemblies\TurboMegaMod.dll'; source='InGameDemonXenotypeProbe.cs'; flag='-tmm-supermutant-xenotype-probe'; report='DemonXenotypeProbe.json'; ui='DemonXenotypeUiProbe.json'; key='superMutantXenotype'; prefix='SuperMutantXenotype' } }
    'GhoulXenotype' { @{ folder=''; id='turbomegamod.ghoul.xenotype'; dll='Assemblies\TurboMegaMod.dll'; source='InGameDemonXenotypeProbe.cs'; flag='-tmm-ghoul-xenotype-probe'; report='DemonXenotypeProbe.json'; ui='DemonXenotypeUiProbe.json'; key='ghoulXenotype'; prefix='GhoulXenotype' } }
    'LeviathanXenotype' { @{ folder=''; id='turbomegamod.leviathan.xenotype'; dll='Assemblies\TurboMegaMod.dll'; source='InGameDemonXenotypeProbe.cs'; flag='-tmm-leviathan-xenotype-probe'; report='DemonXenotypeProbe.json'; ui='DemonXenotypeUiProbe.json'; key='leviathanXenotype'; prefix='LeviathanXenotype' } }
    'StoryEngine' { @{ folder=''; id='turbomegamod.story.engine'; dll='Assemblies\TurboMegaMod.dll'; source='InGameStoryEngineProbe.cs'; flag='-tmm-story-probe'; report='StoryProbe.json'; ui='StoryUiProbe.json'; key='storyEngine'; prefix='StoryEngine' } }
    'ColonyRoles' { @{ folder=''; id='turbomegamod.colony.roles'; dll='Assemblies\TurboMegaMod.dll'; source='InGameColonyRolesProbe.cs'; flag='-tmm-colony-roles-probe'; report='ColonyRolesProbe.json'; ui='ColonyRolesUiProbe.json'; key='colonyRoles'; prefix='ColonyRoles' } }
    'HotelVisit' { @{ folder=''; id='turbomegamod.hotel.visit'; dll='Assemblies\TurboMegaMod.dll'; source='InGameHotelVisitProbe.cs'; flag='-tmm-hotel-visit-probe'; report='HotelVisitProbe.json'; ui='HotelVisitUiProbe.json'; key='hotelVisit'; prefix='HotelVisit' } }
    'AngelXenotype' { @{ folder=''; id='turbomegamod.angel.xenotype'; dll='Assemblies\TurboMegaMod.dll'; source='InGameDemonXenotypeProbe.cs'; flag='-tmm-angel-xenotype-probe'; report='DemonXenotypeProbe.json'; ui='DemonXenotypeUiProbe.json'; key='angelXenotype'; prefix='AngelXenotype' } }
    'DemonXenotype' { @{ folder=''; id='turbomegamod.demon.xenotype'; dll='Assemblies\TurboMegaMod.dll'; source='InGameDemonXenotypeProbe.cs'; flag='-tmm-demon-xenotype-probe'; report='DemonXenotypeProbe.json'; ui='DemonXenotypeUiProbe.json'; key='demonXenotype'; prefix='DemonXenotype' } }
    'HeroRegistry' { @{ folder=''; id='turbomegamod.hero.registry'; dll='Assemblies\TurboMegaMod.dll'; source='InGameHeroRegistryProbe.cs'; flag='-tmm-hero-registry-probe'; report='HeroRegistryProbe.json'; ui='HeroRegistryUiProbe.json'; key='heroRegistry'; prefix='HeroRegistry' } }
    'OutpostShipment' { @{ folder=''; id='turbomegamod.outpost.shipment'; dll='Assemblies\TurboMegaMod.dll'; source='InGameOutpostShipmentProbe.cs'; flag='-tmm-outpost-shipment-probe'; report='OutpostShipmentProbe.json'; ui='OutpostShipmentUiProbe.json'; key='outpostShipment'; prefix='OutpostShipment' } }
    'OutpostCalendar' { @{ folder=''; id='turbomegamod.outpost.calendar'; dll='Assemblies\TurboMegaMod.dll'; source='InGameOutpostCalendarProbe.cs'; flag='-tmm-outpost-calendar-probe'; report='OutpostCalendarProbe.json'; ui='OutpostCalendarUiProbe.json'; key='outpostCalendar'; prefix='OutpostCalendar' } }
    'Outposts' { @{ folder=''; id='turbomegamod.outposts'; dll='Assemblies\TurboMegaMod.dll'; source='InGameStrategicOutpostsProbe.cs'; flag='-tmm-outpost-probe'; report='OutpostProbe.json'; ui='OutpostUiProbe.json'; key='outposts'; prefix='Outposts' } }
    'WorldTraffic' { @{ folder=''; id='turbomegamod.world.traffic'; dll='Assemblies\TurboMegaMod.dll'; source='InGameWorldTrafficProbe.cs'; flag='-tmm-world-traffic-probe'; report='WorldTrafficProbe.json'; ui='WorldTrafficUiProbe.json'; key='worldTraffic'; prefix='WorldTraffic' } }
    'FriendlyVisit' { @{ folder=''; id='turbomegamod.friendly.visit'; dll='Assemblies\TurboMegaMod.dll'; source='InGameFriendlyVisitProbe.cs'; flag='-tmm-friendly-visit-probe'; report='FriendlyVisitProbe.json'; ui='FriendlyVisitUiProbe.json'; key='friendlyVisit'; prefix='FriendlyVisit' } }
    'RegionalWorld' { @{ folder=''; id='turbomegamod.regional.world'; dll='Assemblies\TurboMegaMod.dll'; source='InGameRegionalWorldProbe.cs'; flag='-tmm-regional-probe'; report='RegionalWorldProbe.json'; ui='RegionalWorldUiProbe.json'; key='regionalWorld'; prefix='RegionalWorld' } }
    'ClinicAdmissionAcceptance' { @{ folder=''; id='turbomegamod.clinic.admission'; dll='Assemblies\TurboMegaMod.dll'; source='InGameClinicAdmissionAcceptanceProbe.cs'; flag='-tmm-clinic-admission-probe'; report='ClinicAdmissionAcceptanceProbe.json'; ui='ClinicAdmissionAcceptanceUiProbe.json'; key='clinicAdmissionAcceptance'; prefix='ClinicAdmissionAcceptance' } }
    'VisitorServiceAcceptance' { @{ folder=''; id='turbomegamod.service.acceptance'; dll='Assemblies\TurboMegaMod.dll'; source='InGameVisitorServiceAcceptanceProbe.cs'; flag='-tmm-service-acceptance-probe'; report='VisitorServiceAcceptanceProbe.json'; ui='VisitorServiceAcceptanceUiProbe.json'; key='visitorServiceAcceptance'; prefix='VisitorServiceAcceptance' } }
    'OrdinaryPurse' { @{ folder=''; id='turbomegamod.ordinary.purse'; dll='Assemblies\TurboMegaMod.dll'; source='InGameOrdinaryPurseProbe.cs'; flag='-tmm-ordinary-purse-probe'; report='OrdinaryPurseProbe.json'; ui='OrdinaryPurseUiProbe.json'; key='ordinaryPurse'; prefix='OrdinaryPurse' } }
    'OpeningVisit' { @{ folder=''; id='turbomegamod.opening'; dll='Assemblies\TurboMegaMod.dll'; source='InGameOpeningVisitProbe.cs'; flag='-tmm-opening-probe'; report='OpeningVisitProbe.json'; ui='OpeningVisitUiProbe.json'; key='openingVisit'; prefix='OpeningVisit' } }
    'FactionRansomPolicy' { @{ folder=''; id='turbomegamod.ransom.policy'; dll='Assemblies\TurboMegaMod.dll'; source='InGameFactionRansomPolicyProbe.cs'; flag='-tmm-ransom-policy-probe'; report='FactionRansomPolicyProbe.json'; ui='FactionRansomPolicyUiProbe.json'; key='factionRansomPolicy'; prefix='FactionRansomPolicy' } }
    'ServiceReadiness' { @{ folder=''; id='turbomegamod.readiness'; dll='Assemblies\TurboMegaMod.dll'; source='InGameServiceReadinessProbe.cs'; flag='-tmm-readiness-probe'; report='ServiceReadinessProbe.json'; ui='ServiceReadinessUiProbe.json'; key='serviceReadiness'; prefix='ServiceReadiness' } }
    'RestaurantMenu' { @{ folder=''; id='turbomegamod.menu'; dll='Assemblies\TurboMegaMod.dll'; source='InGameRestaurantMenuProbe.cs'; flag='-tmm-menu-probe'; report='RestaurantMenuProbe.json'; ui='RestaurantMenuUiProbe.json'; key='restaurantMenu'; prefix='RestaurantMenu' } }
    'FactionRansom' { @{ folder=''; id='turbomegamod.ransom'; dll='Assemblies\TurboMegaMod.dll'; source='InGameFactionRansomProbe.cs'; flag='-tmm-ransom-probe'; report='FactionRansomProbe.json'; ui='FactionRansomUiProbe.json'; key='factionRansom'; prefix='FactionRansom' } }
    'PawnOverview' { @{ folder=''; id='turbomegamod.pawnoverview'; dll='Assemblies\TurboMegaMod.dll'; source='InGamePawnOverviewProbe.cs'; flag='-tmm-hud-probe'; report='PawnOverviewProbe.json'; ui='PawnOverviewUiProbe.json'; key='pawnOverview'; prefix='PawnOverview' } }
    'AreaCacheBaseline' { @{ folder=''; id='turbomegamod.area'; dll='Assemblies\TurboMegaMod.dll'; source='InGameAreaCacheProbe.cs'; flag='-tmm-area-baseline'; report='AreaCacheProbe.json'; ui='AreaCacheUiProbe.json'; key='areaCache'; prefix='AreaCacheBaseline' } }
    'AreaCache' { @{ folder=''; id='turbomegamod.area'; dll='Assemblies\TurboMegaMod.dll'; source='InGameAreaCacheProbe.cs'; flag='-tmm-area-cache-probe'; report='AreaCacheProbe.json'; ui='AreaCacheUiProbe.json'; key='areaCache'; prefix='AreaCache' } }
    'Addiction' { @{ folder=''; id='turbomegamod.addiction'; dll='Assemblies\TurboMegaMod.dll'; source='InGameAddictionProbe.cs'; flag='-tmm-addiction-probe'; report='AddictionProbe.json'; ui='AddictionUiProbe.json'; key='addiction'; prefix='Addiction' } }
    'Housekeeping' { @{ folder=''; id='turbomegamod.housekeeping'; dll='Assemblies\TurboMegaMod.dll'; source='InGameHousekeepingProbe.cs'; flag='-tmm-housekeeping-probe'; report='HousekeepingProbe.json'; ui='HousekeepingUiProbe.json'; key='housekeeping'; prefix='Housekeeping' } }
    'WorkContract' { @{ folder=''; id='turbomegamod.contract'; dll='Assemblies\TurboMegaMod.dll'; source='InGameWorkContractProbe.cs'; flag='-tmm-contract-probe'; report='WorkContractProbe.json'; ui='WorkContractUiProbe.json'; key='workContract'; prefix='WorkContract' } }
    'Pricing' { @{ folder=''; id='turbomegamod.pricing'; dll='Assemblies\TurboMegaMod.dll'; source='InGamePricingProbe.cs'; flag='-tmm-pricing-probe'; report='PricingProbe.json'; ui='PricingUiProbe.json'; key='pricing'; prefix='Pricing' } }
    'GeneticSupply' { @{ folder=''; id='turbomegamod.genetic.supply'; dll='Assemblies\TurboMegaMod.dll'; source='InGameGeneticSupplyProbe.cs'; flag='-tmm-genetic-supply-probe'; report='GeneticSupplyProbe.json'; ui='GeneticSupplyUiProbe.json'; key='geneticSupply'; prefix='GeneticSupply' } }
    'Hemogen' { @{ folder=''; id='turbomegamod.hemogen'; dll='Assemblies\TurboMegaMod.dll'; source='InGameHemogenProbe.cs'; flag='-tmm-hemogen-probe'; report='HemogenProbe.json'; ui='HemogenUiProbe.json'; key='hemogen'; prefix='Hemogen' } }
    'Deathrest' { @{ folder=''; id='turbomegamod.deathrest'; dll='Assemblies\TurboMegaMod.dll'; source='InGameDeathrestProbe.cs'; flag='-tmm-deathrest-probe'; report='DeathrestProbe.json'; ui='DeathrestUiProbe.json'; key='deathrest'; prefix='Deathrest' } }
    'Outdoor' { @{ folder=''; id='turbomegamod.outdoor'; dll='Assemblies\TurboMegaMod.dll'; source='InGameOutdoorProbe.cs'; flag='-tmm-outdoor-probe'; report='OutdoorProbe.json'; ui='OutdoorUiProbe.json'; key='outdoor'; prefix='Outdoor' } }
    'Vip' { @{ folder=''; id='turbomegamod.vip'; dll='Assemblies\TurboMegaMod.dll'; source='InGameVipProbe.cs'; flag='-tmm-vip-probe'; report='VipProbe.json'; ui='VipUiProbe.json'; key='vip'; prefix='Vip' } }
    'Dossier' { @{ folder=''; id='turbomegamod.dossier'; dll='Assemblies\TurboMegaMod.dll'; source='InGameDossierProbe.cs'; flag='-tmm-dossier-probe'; report='DossierProbe.json'; ui='DossierUiProbe.json'; key='dossier'; prefix='Dossier' } }
    'Wholesale' { @{ folder=''; id='turbomegamod.wholesale'; dll='Assemblies\TurboMegaMod.dll'; source='InGameWholesaleProbe.cs'; flag='-tmm-wholesale-probe'; report='WholesaleProbe.json'; ui='WholesaleUiProbe.json'; key='wholesale'; prefix='Wholesale' } }
    'SalesDelivery' { @{ folder=''; id='turbomegamod.delivery'; dll='Assemblies\TurboMegaMod.dll'; source='InGameSalesDeliveryProbe.cs'; flag='-tmm-delivery-probe'; report='SalesDeliveryProbe.json'; ui='SalesDeliveryUiProbe.json'; key='salesDelivery'; prefix='SalesDelivery' } }
    'Sales' { @{ folder=''; id='turbomegamod.sales'; dll='Assemblies\TurboMegaMod.dll'; source='InGameSalesProbe.cs'; flag='-tmm-sales-probe'; report='SalesProbe.json'; ui='SalesUiProbe.json'; key='sales'; prefix='Sales' } }
    'Recruit' { @{ folder=''; id='turbomegamod.recruit'; dll='Assemblies\TurboMegaMod.dll'; source='InGameRecruitProbe.cs'; flag='-tmm-recruit-probe'; report='RecruitProbe.json'; ui='RecruitUiProbe.json'; key='recruit'; prefix='Recruit' } }
    'ClinicGuest' { @{ folder=''; id='turbomegamod.clinicguest'; dll='Assemblies\TurboMegaMod.dll'; source='InGameClinicGuestProbe.cs'; flag='-tmm-clinicguest-probe'; report='ClinicGuestProbe.json'; ui='ClinicGuestUiProbe.json'; key='clinicGuest'; prefix='ClinicGuest' } }
    'Company' { @{ folder=''; id='turbomegamod.company'; dll='Assemblies\TurboMegaMod.dll'; source='InGameCompanyProbe.cs'; flag='-tmm-company-probe'; report='CompanyProbe.json'; ui='CompanyUiProbe.json'; key='company'; prefix='Company' } }
    'ComplexLayout' { @{ folder=''; id='turbomegamod.layout'; dll='Assemblies\TurboMegaMod.dll'; source='InGameComplexLayoutProbe.cs'; flag='-tmm-layout-probe'; report='ComplexLayoutProbe.json'; ui='ComplexLayoutUiProbe.json'; key='complexLayout'; prefix='ComplexLayout' } }
    'Clinic' { @{ folder=''; id='turbomegamod.clinic'; dll='Assemblies\TurboMegaMod.dll'; source='InGameClinicProbe.cs'; flag='-tmm-clinic-probe'; report='ClinicProbe.json'; ui='ClinicUiProbe.json'; key='clinic'; prefix='Clinic' } }
    'Complex' { @{ folder=''; id='turbomegamod.complex'; dll='Assemblies\TurboMegaMod.dll'; source='InGameComplexProbe.cs'; flag='-tmm-complex-probe'; report='ComplexProbe.json'; ui='ComplexUiProbe.json'; key='complex'; prefix='Complex' } }
    'Restaurant' { @{ folder=''; id='turbomegamod.restaurant'; dll='Assemblies\TurboMegaMod.dll'; source='InGameRestaurantProbe.cs'; flag='-tmm-restaurant-probe'; report='RestaurantProbe.json'; ui='RestaurantUiProbe.json'; key='restaurant'; prefix='Restaurant' } }
    'Hospitality' { @{ folder='Hospitality (Continued)'; id='orion.hospitality'; dll='Components\Hospitality\1.6\Assemblies\Hospitality.dll'; source='InGameHospitalityProbe.cs'; flag='-tmm-hospitality-probe'; report='HospitalityProbe.json'; ui='HospitalityUiProbe.json'; key='hospitality'; prefix='Hospitality' } }
    'Farming' { @{ folder=''; id='turbomegamod.farming'; dll='Assemblies\TurboMegaMod.dll'; source='InGameFarmingProbe.cs'; flag='-tmm-farming-probe'; report='FarmingProbe.json'; ui='FarmingUiProbe.json'; key='farming'; prefix='Farming' } }
    'Harmony' { @{ folder='2009463077'; id='brrainz.harmony'; dll='Components\Harmony\1.6\Assemblies\HarmonyMod.dll'; source='InGameHarmonyProbe.cs'; flag='-tmm-harmony-probe'; report='HarmonyProbe.json'; ui='HarmonyUiProbe.json'; key='harmony'; prefix='Harmony' } }
    'VanillaExpandedFramework' { @{ folder='Vanilla Expanded Framework (Библиотека)'; id='oskarpotocki.vanillafactionsexpanded.core'; dll='Components\VanillaExpandedFramework\1.7\Assemblies\VEF.dll'; source='InGameVefProbe.cs'; flag='-tmm-vef-probe'; report='VefProbe.json'; ui='VefUiProbe.json'; key='vef'; prefix='Vef' } }
    'MapPreview' { @{ folder='Map Preview (Предпросмотр карты)'; id='m00nl1ght.mappreview'; dll='Components\MapPreview\Assemblies\LunarLoader.dll'; source='InGameMapPreviewProbe.cs'; flag='-tmm-preview-probe'; report='PreviewProbe.json'; ui='PreviewUiProbe.json'; key='preview'; prefix='Preview' } }
    'CharacterEditor' { @{ folder='CharacterEditor'; id='void.charactereditor'; dll='Components\CharacterEditor\Assemblies\CharacterEditor.dll'; source='InGameCharacterEditorProbe.cs'; flag='-tmm-editor-probe'; report='EditorProbe.json'; ui='EditorUiProbe.json'; key='editor'; prefix='Editor' } }
    'MeleeAnimation' { @{ folder='Melee Animation (Анимация ближнего боя)'; id='co.uk.epicguru.meleeanimation'; dll='Components\MeleeAnimation\Assemblies\zAnimationMod.dll'; source='InGameMeleeProbe.cs'; flag='-tmm-melee-probe'; report='MeleeProbe.json'; ui='MeleeUiProbe.json'; key='melee'; prefix='Melee' } }
    'HugsLib' { @{ folder='HugsLib (Библиотека)'; id='unlimitedhugs.hugslib'; dll='Components\HugsLib\Assemblies\HugsLib.dll'; source='InGameHugsLibProbe.cs'; flag='-tmm-hugs-probe'; report='HugsProbe.json'; ui='HugsUiProbe.json'; key='hugsLib'; prefix='Hugs' } }
    'AdaptiveStorage' { @{ folder='Adaptive Storage Framework (Библиотека)'; id='adaptive.storage.framework'; dll='Components\AdaptiveStorage\Assemblies\AdaptiveStorageFramework.dll'; source='InGameAdaptiveStorageProbe.cs'; flag='-tmm-storage-probe'; report='StorageProbe.json'; ui='StorageUiProbe.json'; key='adaptiveStorage'; prefix='Storage' } }
    'XmlExtensions' { @{ folder='XML Extensions (Библиотека)'; id='imranfish.xmlextensions'; dll='Components\XmlExtensions\Assemblies\XmlExtensions.dll'; source='InGameXmlProbe.cs'; flag='-tmm-xml-probe'; report='XmlProbe.json'; ui='XmlUiProbe.json'; key='xmlExtensions'; prefix='XmlExtensions' } }
    'WallsAreSolid' { @{ folder='Walls Are Solid (Усиленные стены)'; id='victor.wallsaresolid'; dll='Components\WallsAreSolid\Assemblies\WallsAreSolid.dll'; source='InGameWallsProbe.cs'; flag='-tmm-walls-probe'; report='WallsProbe.json'; ui='WallsUiProbe.json'; key='walls'; prefix='WallsAreSolid' } }
    'FSharpCore' { @{ folder='FSharp.Core'; id='latta.fsharp.core'; dll='Components\FSharpCore\Assemblies\FSharp.Core.dll'; source='InGameFSharpProbe.cs'; flag='-tmm-fsharp-probe'; report='FSharpProbe.json'; ui='FSharpUiProbe.json'; key='fsharp'; prefix='FSharpCore' } }
    'DynamicTradeInterface' { @{ folder='Dynamic Trade Interface'; id='zeracronius.dynamictradeinterface'; dll='Components\DynamicTradeInterface\Assemblies\DynamicTradeInterface.dll'; source='InGameTradeProbe.cs'; flag='-tmm-trade-probe'; report='TradeProbe.json'; ui='TradeUiProbe.json'; key='trade'; prefix='DynamicTradeInterface' } }
    'UsefulMarks' { @{ folder='Useful Marks (Маркеры для пешек)'; id='andromeda.usefulmarks'; dll='Components\UsefulMarks\Assemblies\UsefulColonistBar.dll'; source='InGameMarksProbe.cs'; flag='-tmm-marks-probe'; report='MarksProbe.json'; ui='MarksUiProbe.json'; key='marks'; prefix='UsefulMarks' } }
    'ShowMeYourHands' { @{ folder='Show Me Your Hands (Анимация рукоружия)'; id='mlie.showmeyourhands'; dll='Components\ShowMeYourHands\Assemblies\ShowMeYourHands.dll'; source='InGameHandsProbe.cs'; flag='-tmm-hands-probe'; report='HandsProbe.json'; ui='HandsUiProbe.json'; key='hands'; prefix='ShowMeYourHands' } }
    'MorePlanning' { @{ folder='More Planning'; id='mlie.moreplanning'; dll='Components\MorePlanning\Assemblies\MorePlanning.dll'; source='InGamePlanningProbe.cs'; flag='-tmm-planning-probe'; report='PlanningProbe.json'; ui='PlanningUiProbe.json'; key='planning'; prefix='MorePlanning' } }
    'NiceBillTab' { @{ folder='Nice Bill Tab (Фильтр рецептов)'; id='andromeda.nicebilltab'; dll='Components\NiceBillTab\Assemblies\NiceBillTab.dll'; source='InGameNiceBillProbe.cs'; flag='-tmm-nicebill-probe'; report='NiceBillProbe.json'; ui='NiceBillUiProbe.json'; key='bills'; prefix='NiceBillTab' } }
    'PickUpAndHaul' { @{ folder='Pick Up And Haul (Переноска нескольких предметов)'; id='mehni.pickupandhaul'; dll='Components\PickUpAndHaul\Assemblies\PickUpAndHaul.dll'; source='InGamePickUpAndHaulProbe.cs'; flag='-tmm-hauling-probe'; report='PickUpAndHaulProbe.json'; ui='PickUpAndHaulUiProbe.json'; key='hauling'; prefix='PickUpAndHaul' } }
    'SimpleSidearms' { @{ folder='Simple Sidearms (Ношение двух видов оружия)'; id='petetimessix.simplesidearms'; dll='Components\SimpleSidearms\Assemblies\SimpleSidearms.dll'; source='InGameSimpleSidearmsProbe.cs'; flag='-tmm-sidearms-probe'; report='SimpleSidearmsProbe.json'; ui='SimpleSidearmsUiProbe.json'; key='sidearms'; prefix='SimpleSidearms' } }
    'RunAndGun' { @{ folder='RunAndGun (Стрельба на ходу)'; id='roolo.runandgun.kotobike'; dll='Components\RunAndGun\Assemblies\RunAndGun.dll'; source='InGameRunAndGunProbe.cs'; flag='-tmm-runandgun-probe'; report='RunAndGunProbe.json'; ui='RunAndGunUiProbe.json'; key='runAndGun'; prefix='RunAndGun' } }
    'CommonSense' { @{ folder='Common Sense (Умные действия колонистов)'; id='avilmask.commonsense'; dll='Components\CommonSense\Assemblies\CommonSense.dll'; source='InGameCommonSenseProbe.cs'; flag='-tmm-commonsense-probe'; report='CommonSenseProbe.json'; ui='CommonSenseUiProbe.json'; key='commonSense'; prefix='CommonSense' } }
    'SnapOut' { @{ folder='Snap Out! (Успокоение срывающихся колонистов)'; id='weilbyte.snapout'; dll='Components\SnapOut\Assemblies\SnapOut.dll'; source='InGameSnapOutProbe.cs'; flag='-tmm-snapout-probe'; report='SnapOutProbe.json'; ui='SnapOutUiProbe.json'; key='snapOut'; prefix='SnapOut' } }
    'DevInYourLanguage' { @{ folder='Dev In Your Language'; id='latta.devl10n'; dll='Components\DevInYourLanguage\Assemblies\DevInYourLanguage.dll'; source='InGameDevMenuProbe.cs'; flag='-tmm-devmenu-probe'; report='DevMenuProbe.json'; ui='DevMenuUiProbe.json'; key='devMenu'; prefix='DevMenu' } }
    'RealisticRooms' { @{ folder='Realistic Rooms Rewritten (Снижение требований к комнатам)'; id='lucifer.realisticrooms'; dll='Components\RealisticRooms\Assemblies\RealisticRoomsRewritten.dll'; source='InGameRoomsProbe.cs'; flag='-tmm-rooms-probe'; report='RoomsProbe.json'; ui='RoomsUiProbe.json'; key='rooms'; prefix='Rooms' } }
    'AlmostThere' { @{ folder='Almost There! (Караваны не спят)'; id='duz.almosttherefork'; dll='Components\AlmostThere\Standard\Assemblies\CaravanDontRest.dll'; source='InGameAlmostThereProbe.cs'; flag='-tmm-almostthere-probe'; report='AlmostThereProbe.json'; ui='AlmostThereUiProbe.json'; key='caravan'; prefix='AlmostThere' } }
}
$regressions = @()
if ($WithCoreRegression) {
    if ($Component -ne 'Harmony') { throw 'Core library regression is defined for Harmony.' }
    $regressions = @(
        @{ name='VEF'; source='InGameVefProbe.cs'; flag='-tmm-vef-probe'; report='VefProbe.json'; ui='VefUiProbe.json' },
        @{ name='MapPreview'; source='InGameMapPreviewProbe.cs'; flag='-tmm-preview-probe'; report='PreviewProbe.json'; ui='PreviewUiProbe.json' },
        @{ name='AdaptiveStorage'; source='InGameAdaptiveStorageProbe.cs'; flag='-tmm-storage-probe'; report='StorageProbe.json'; ui='StorageUiProbe.json' },
        @{ name='CommonSense'; source='InGameCommonSenseProbe.cs'; flag='-tmm-commonsense-probe'; report='CommonSenseProbe.json'; ui='CommonSenseUiProbe.json' },
        @{ name='HugsLib'; source='InGameHugsLibProbe.cs'; flag='-tmm-hugs-probe'; report='HugsProbe.json'; ui='HugsUiProbe.json' }
    )
}
if (Get-Process RimWorld -ErrorAction SilentlyContinue) { throw 'Close RimWorld before starting the isolated test.' }
if ($OriginalActive -and $FullSet) { throw 'Use -OriginalActive and -FullSet separately.' }
if ($WithHands -and $Component -ne 'MeleeAnimation') { throw 'Paired hands regression is defined for MeleeAnimation.' }
if ($WithRunAndGun -and $Component -ne 'HugsLib') { throw 'Paired RunAndGun regression is defined for HugsLib.' }
if ($WithWallsAreSolid -and $Component -ne 'XmlExtensions') { throw 'Paired walls regression is defined for XmlExtensions.' }
if ($WithNiceBillTab -and $Component -ne 'UsefulMarks') { throw 'Combined menu regression is currently defined for UsefulMarks.' }
if ($OriginalActive -and !(Test-Path -LiteralPath (Join-Path $gamePath ('Mods\' + $definition.folder + '\About\About.xml')))) {
    throw ('Restore original ' + $Component + ' before testing -OriginalActive.')
}
if (!$UseBuiltAssembly) { & (Join-Path $PSScriptRoot 'build_assembly.ps1') }
elseif (!(Test-Path -LiteralPath (Join-Path $projectPath 'Assemblies\TurboMegaMod.dll'))) { throw 'Production assembly is missing.' }
if ($UseBuiltAssembly) {
    $assemblyTime=(Get-Item -LiteralPath (Join-Path $projectPath 'Assemblies\TurboMegaMod.dll')).LastWriteTimeUtc
    if (@(Get-ChildItem -LiteralPath @((Join-Path $projectPath 'Source'),(Join-Path $projectPath 'Source\Wholesale')) -Filter '*.cs' -File | Where-Object LastWriteTimeUtc -gt $assemblyTime).Count) { throw 'Sources changed after the production build; rebuild before using -UseBuiltAssembly.' }
}
$referencePath = Join-Path $PSScriptRoot 'Build\RimRef-1.6.4871\ref\net472'
$references = @('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','System.Xml.dll','System.Xml.Linq.dll','Assembly-CSharp.dll','UnityEngine.CoreModule.dll','UnityEngine.IMGUIModule.dll','UnityEngine.TextRenderingModule.dll','Unity.Mathematics.dll') |
    ForEach-Object { '/reference:' + (Join-Path $referencePath $_) }
$references += '/reference:' + (& (Join-Path $PSScriptRoot 'get_harmony_reference.ps1'))
$references += '/reference:' + (Join-Path $projectPath $definition.dll)
if ($Component -eq 'Hospitality') { $references += '/reference:' + (Join-Path $projectPath 'Assemblies\TurboMegaMod.dll') }
if ($WithCoreRegression) { $references += '/reference:' + (Join-Path $projectPath 'Components\HugsLib\Assemblies\HugsLib.dll') }
$builtProbe = Join-Path $PSScriptRoot ('Build\' + $Component + 'Probe.dll')
$sources = @('InGameLocalizationProbe.cs','InGameRenderingProbe.cs','InGameGrammarProbe.cs',$definition.source) |
    ForEach-Object { Join-Path $projectPath ('Tests\' + $_) }
foreach ($regression in $regressions) { $sources += Join-Path $projectPath ('Tests\' + $regression.source) }
if ($Component -eq 'Wholesale') { $sources += Join-Path $projectPath 'Tests\WholesaleDelayCases.cs' }
if ($Component -eq 'Clinic') { $sources += Join-Path $projectPath 'Tests\MedicalAttributionFixture.cs' }
if ($Component -eq 'ComplexLayout') { $sources += Join-Path $projectPath 'Tests\ManualGreenhouseFixture.cs'; $sources += Join-Path $projectPath 'Tests\ReceptionNavigationFixture.cs' }
if ($WithNiceBillTab) { $sources += Join-Path $projectPath 'Tests\InGameNiceBillProbe.cs' }
if ($WithHands) { $sources += Join-Path $projectPath 'Tests\InGameHandsProbe.cs' }
if ($WithRunAndGun) { $sources += Join-Path $projectPath 'Tests\InGameRunAndGunProbe.cs' }
if ($WithWallsAreSolid) { $sources += Join-Path $projectPath 'Tests\InGameWallsProbe.cs' }
& (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe') /noconfig /nologo /nostdlib+ /target:library (('/out:') + $builtProbe) @references @sources
if ($LASTEXITCODE -ne 0) { throw ($Component + ' probe compile failed') }
if ($CompileProbeOnly) { Write-Output ('Compiled probe: ' + $builtProbe); return }
$label = if ($FullSet) { 'FullSet' } elseif ($OriginalActive) { 'OriginalActive' } else { 'Integrated' }
$testRoot = Join-Path $projectPath ('TestRuns\' + $definition.prefix + '-' + $label + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path (Join-Path $testRoot 'Config') -Force | Out-Null
$ids = @('ludeon.rimworld')
foreach ($expansion in @('Royalty','Ideology','Biotech','Anomaly','Odyssey')) {
    if (Test-Path -LiteralPath (Join-Path $gamePath ('Data\' + $expansion + '\About\About.xml'))) { $ids += 'ludeon.rimworld.' + $expansion.ToLowerInvariant() }
}

if (!$OriginalActive) { $ids = @($ids | Where-Object { $_ -ne $definition.id }) }
if ($OriginalActive) { if ($Component -eq 'Harmony') { $ids = @($definition.id) + $ids } else { $ids += $definition.id } }
$ids += 'colonyproject.integrated'
$modsXml = '<ModsConfigData><version>1.7.5000 rev1275</version><activeMods>' + (($ids | ForEach-Object { '<li>' + $_ + '</li>' }) -join '') + '</activeMods></ModsConfigData>'
if ($FullSet) {
    $userConfig = Join-Path $env:USERPROFILE 'AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Config'
    [xml]$fullConfig = [IO.File]::ReadAllText((Join-Path $userConfig 'ModsConfig.xml'))
    # A second PC may still have all retired originals enabled. Test the
    # integrated configuration before removing anything from its real profile.
    $integratedManifest = Get-Content -LiteralPath (Join-Path $projectPath 'Documentation\UtilityComponents.json') -Raw | ConvertFrom-Json
    $integratedIds = @($integratedManifest.PSObject.Properties | ForEach-Object { $_.Value.packageId.ToLowerInvariant() })
    foreach ($node in @($fullConfig.SelectNodes('/ModsConfigData/activeMods/li'))) {
        if ($node.InnerText.ToLowerInvariant() -in $integratedIds) { $null = $node.ParentNode.RemoveChild($node) }
    }
    if ('colonyproject.integrated' -notin @($fullConfig.ModsConfigData.activeMods.li)) { throw 'Turbo mega mod must be active in the full-set profile.' }
    $integratedNode = $fullConfig.SelectSingleNode('/ModsConfigData/activeMods/li[text()="colonyproject.integrated"]')
    $null = $integratedNode.ParentNode.AppendChild($integratedNode)
    $modsXml = $fullConfig.OuterXml
    foreach ($file in @(Get-ChildItem -LiteralPath $userConfig -File -Filter 'Mod_*.xml')) {
        Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $testRoot ('Config\' + $file.Name))
    }
    $cache = Join-Path $userConfig 'TrueTerrainColorsCache.xml'
    if (Test-Path -LiteralPath $cache) { Copy-Item -LiteralPath $cache -Destination (Join-Path $testRoot 'Config\TrueTerrainColorsCache.xml') }
    $userHugs = Join-Path (Split-Path -Parent $userConfig) 'HugsLib'
    if (Test-Path -LiteralPath $userHugs) {
        $testHugs = Join-Path $testRoot 'HugsLib'
        New-Item -ItemType Directory -Path $testHugs -Force | Out-Null
        foreach ($name in @('ModSettings.xml','LastSeenNews.xml','SpottedMods.xml')) {
            $source = Join-Path $userHugs $name
            if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination (Join-Path $testHugs $name) }
        }
    }
}
# Reuse the same terrain-color cache on every isolated profile. This avoids
# measuring a fresh cache rebuild as part of each unrelated component test.
$existingColors = Join-Path $env:USERPROFILE 'AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Config\TrueTerrainColorsCache.xml'
if (Test-Path -LiteralPath $existingColors) { Copy-Item -LiteralPath $existingColors -Destination (Join-Path $testRoot 'Config\TrueTerrainColorsCache.xml') -Force }
[IO.File]::WriteAllText((Join-Path $testRoot 'Config\ModsConfig.xml'), $modsXml)
[IO.File]::WriteAllText((Join-Path $testRoot 'Config\Prefs.xml'), '<PrefsData><langFolderName>Russian (Русский)</langFolderName><devMode>True</devMode><screenWidth>1280</screenWidth><screenHeight>800</screenHeight><fullscreen>False</fullscreen><runInBackground>True</runInBackground><volumeMaster>0</volumeMaster></PrefsData>')
$installedProbe = Join-Path $projectPath 'Assemblies\TurboMegaMod.TestProbe.dll'
$process = $null
$probeInstalled = $false
try {
    if (Test-Path -LiteralPath $installedProbe) { throw 'A test probe is already installed.' }
    Copy-Item -LiteralPath $builtProbe -Destination $installedProbe
    $probeInstalled = $true
    $arguments = @(
        ('"-savedatafolder=' + $testRoot + '"'), '-quicktest','-tmm-localization-probe','-tmm-render-probe','-tmm-grammar-probe'
    )
    if ($definition.flag -is [System.Collections.IEnumerable] -and $definition.flag -isnot [string]) {
        foreach ($f in $definition.flag) { $arguments += $f }
    } else {
        $arguments += $definition.flag
    }
    foreach ($regression in $regressions) { $arguments += $regression.flag }
    if ($WithNiceBillTab) { $arguments += '-tmm-nicebill-probe' }
    if ($WithHands) { $arguments += '-tmm-hands-probe' }
    if ($WithRunAndGun) { $arguments += '-tmm-runandgun-probe' }
    if ($WithWallsAreSolid) { $arguments += '-tmm-walls-probe' }
    $process = Start-Process -FilePath (Join-Path $gamePath 'RimWorld.exe') -WorkingDirectory $gamePath -ArgumentList $arguments -WindowStyle Hidden -RedirectStandardOutput (Join-Path $testRoot 'stdout.log') -RedirectStandardError (Join-Path $testRoot 'stderr.log') -PassThru
    Write-Output ('TestRoot: ' + $testRoot)
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    $reports = @('LocalizationProbe.json',$definition.report,'GpuMapProbe.json',$definition.ui,'GrammarProbe.json')
    foreach ($regression in $regressions) { $reports += @($regression.report, $regression.ui) }
    if ($WithNiceBillTab) { $reports += @('NiceBillProbe.json','NiceBillUiProbe.json') }
    if ($WithHands) { $reports += @('HandsProbe.json','HandsUiProbe.json') }
    if ($WithRunAndGun) { $reports += @('RunAndGunProbe.json','RunAndGunUiProbe.json') }
    if ($WithWallsAreSolid) { $reports += @('WallsProbe.json','WallsUiProbe.json') }
    while (@($reports | Where-Object { !(Test-Path -LiteralPath (Join-Path $testRoot $_)) }).Count) {
        if ($process.WaitForExit(1000)) { throw ('Game exited before completing the probes: ' + $testRoot) }
        foreach ($name in $reports) {
            $partialPath = Join-Path $testRoot $name
            if (!(Test-Path -LiteralPath $partialPath)) { continue }
            # A report may be observed while WriteAllText is still completing.
            $partial = $null
            try { $partial = Get-Content -LiteralPath $partialPath -Raw | ConvertFrom-Json } catch { continue }
            if ($null -ne $partial -and 'passed' -in $partial.PSObject.Properties.Name -and $partial.passed -eq $false) {
                throw ('Probe failed: ' + $partialPath + ' ' + (($partial.errors + @($partial.error)) | Where-Object { $_ }) -join ' ')
            }
        }
        if ([DateTime]::UtcNow -gt $deadline) { throw ('Timed out waiting for probes: ' + $testRoot) }
    }
    $localization = Get-Content -LiteralPath (Join-Path $testRoot $reports[0]) -Raw | ConvertFrom-Json
    $componentResult = Get-Content -LiteralPath (Join-Path $testRoot $reports[1]) -Raw | ConvertFrom-Json
    $activity = Get-Content -LiteralPath (Join-Path $testRoot $reports[2]) -Raw | ConvertFrom-Json
    $ui = Get-Content -LiteralPath (Join-Path $testRoot $reports[3]) -Raw | ConvertFrom-Json
    $grammar = Get-Content -LiteralPath (Join-Path $testRoot 'GrammarProbe.json') -Raw | ConvertFrom-Json
    $errors = @(Select-String -LiteralPath (Join-Path $testRoot 'stdout.log') -Pattern '^\d+:\d+:\d+\s+(ERROR|CRIT)')
    $knownExternal = 0
    $vefIssue = 'Field injection: VEF: VEF.AestheticScaling.CachedPawnDataExtensions.GetCachePrePatched: initializer GetDefaultCache must be exactly one static method on VEF.AestheticScaling.CachedPawnDataExtensions returning VEF.AestheticScaling.CachedPawnData and taking the target or nothing (0 found).'
    $odysseyErrors = $errors
    [xml]$runtimeMods = $modsXml
    $legacyVefActive = 'oskarpotocki.vanillafactionsexpanded.core' -in @($runtimeMods.ModsConfigData.activeMods.li)
    if ($legacyVefActive) {
        $vefErrors = @($errors | Where-Object { ($_.Line -replace '^\d+:\d+:\d+\s+ERROR ', '') -ceq $vefIssue })
        if ($vefErrors.Count -eq 1) {
            $knownExternal = 1
            $odysseyErrors = @($errors | Where-Object { $_ -ne $vefErrors[0] })
        }
    }
    if ($odysseyErrors.Count -eq 2 -and $odysseyErrors[0].Line -match 'ERROR Bad string pass when reading rule \[tradeAdj_fem\] \[tradeNoun_fem\]$' -and
        $odysseyErrors[1].Line -match 'ERROR Failed to resolve text\. Trying again with English\. Exception: System.ArgumentNullException:' -and
        (Select-String -LiteralPath (Join-Path $testRoot 'stdout.log') -SimpleMatch 'RimWorld.FactionGenerator.NewGeneratedFaction')) { $knownExternal = 2 }
    if ($legacyVefActive -and $vefErrors.Count -eq 1 -and $knownExternal -eq 2) { $knownExternal = 3 }
    $result = [ordered]@{
        component = $Component; originalComponentActive = [bool]$OriginalActive; fullUserModSet = [bool]$FullSet
        gameVersion = [IO.File]::ReadAllText((Join-Path $gamePath 'Version.txt')).Trim()
        localization = $localization; mapActivity = $activity
        settingsUi = $ui; odysseyGrammar = $grammar
        runtimeErrors = $errors.Count; knownExternalRuntimeErrors = $knownExternal; unexpectedRuntimeErrors = $errors.Count - $knownExternal
        knownExternalMessages = @($errors | ForEach-Object { $_.Line -replace '^\d+:\d+:\d+\s+ERROR ', '' })
        gpuLost = [bool](Select-String -LiteralPath (Join-Path $testRoot 'stdout.log') -SimpleMatch 'VK_ERROR_DEVICE_LOST')
        visualUiVerified = $false; stoppedByTest = $true
        productionAssemblySha256 = (Get-FileHash -LiteralPath (Join-Path $projectPath 'Assemblies\TurboMegaMod.dll') -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    $result[$definition.key] = $componentResult
    $result.passed = $grammar.passed -and $localization.passed -and $componentResult.passed -and $ui.passed -and $activity.framesAdvanced -gt 0 -and
        $activity.ticksAdvanced -gt 0 -and $errors.Count -eq $knownExternal -and !$result.gpuLost
    if ($WithCoreRegression) {
        $result.relatedRegressions = [ordered]@{}
        foreach ($regression in $regressions) {
            $runtime = Get-Content -LiteralPath (Join-Path $testRoot $regression.report) -Raw | ConvertFrom-Json
            $relatedUi = Get-Content -LiteralPath (Join-Path $testRoot $regression.ui) -Raw | ConvertFrom-Json
            $result.relatedRegressions[$regression.name] = @{ runtime=$runtime; ui=$relatedUi; passed=($runtime.passed -and $relatedUi.passed) }
            $result.passed = $result.passed -and $result.relatedRegressions[$regression.name].passed
        }
    }
    if ($WithNiceBillTab) {
        $billProbe = Get-Content -LiteralPath (Join-Path $testRoot 'NiceBillProbe.json') -Raw | ConvertFrom-Json
        $billUi = Get-Content -LiteralPath (Join-Path $testRoot 'NiceBillUiProbe.json') -Raw | ConvertFrom-Json
        $result.relatedNiceBillTab = @{ runtime=$billProbe; ui=$billUi; passed=($billProbe.passed -and $billUi.passed) }
        $result.passed = $result.passed -and $result.relatedNiceBillTab.passed
    }
    if ($WithWallsAreSolid) {
        $wallProbe = Get-Content -LiteralPath (Join-Path $testRoot 'WallsProbe.json') -Raw | ConvertFrom-Json
        $wallUi = Get-Content -LiteralPath (Join-Path $testRoot 'WallsUiProbe.json') -Raw | ConvertFrom-Json
        $result.relatedWallsAreSolid = @{ runtime=$wallProbe; ui=$wallUi; passed=($wallProbe.passed -and $wallUi.passed) }
        $result.passed = $result.passed -and $result.relatedWallsAreSolid.passed
    }
    if ($WithRunAndGun) {
        $shootingProbe = Get-Content -LiteralPath (Join-Path $testRoot 'RunAndGunProbe.json') -Raw | ConvertFrom-Json
        $shootingUi = Get-Content -LiteralPath (Join-Path $testRoot 'RunAndGunUiProbe.json') -Raw | ConvertFrom-Json
        $result.relatedRunAndGun = @{ runtime=$shootingProbe; ui=$shootingUi; passed=($shootingProbe.passed -and $shootingUi.passed) }
        $result.passed = $result.passed -and $result.relatedRunAndGun.passed
    }
    if ($WithHands) {
        $handsProbe = Get-Content -LiteralPath (Join-Path $testRoot 'HandsProbe.json') -Raw | ConvertFrom-Json
        $handsUi = Get-Content -LiteralPath (Join-Path $testRoot 'HandsUiProbe.json') -Raw | ConvertFrom-Json
        $result.relatedHands = @{ runtime=$handsProbe; ui=$handsUi; passed=($handsProbe.passed -and $handsUi.passed) }
        $result.passed = $result.passed -and $result.relatedHands.passed
    }
    $result | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $testRoot 'Result.json') -Encoding utf8
    $result | ConvertTo-Json -Depth 8
    if (!$result.passed) { throw ($Component + ' checks failed; inspect ' + $testRoot) }
    $result | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $projectPath ('Documentation\' + $Component + '-' + $label + '.json')) -Encoding utf8
} finally {
    if ($process -and !$process.HasExited) { $process.Kill(); $process.WaitForExit() }
    if ($probeInstalled -and (Test-Path -LiteralPath $installedProbe)) {
        for ($r = 0; $r -lt 10; $r++) {
            try { Remove-Item -LiteralPath $installedProbe -Force; break } catch { Start-Sleep -Milliseconds 300 }
        }
    }
}
