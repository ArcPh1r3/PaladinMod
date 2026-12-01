using BepInEx;
using BepInEx.Logging;
using EntityStates;
using PaladinMod.Misc;
using PaladinMod.Modules;
using R2API;
using R2API.Utils;
using RoR2;
using RoR2.Orbs;
using RoR2.Projectile;
using RoR2.Skills;
using RoR2.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace PaladinMod
{
    [BepInDependency("com.DestroyedClone.AncientScepter", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.KomradeSpectre.Aetherium", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.K1454.SupplyDrop", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.DrBibop.VRAPI", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.johnedwa.RTAutoSprintEx", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.rune580.riskofoptions", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.bepis.r2api", BepInDependency.DependencyFlags.HardDependency)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.EveryoneNeedSameModVersion)]
    [BepInPlugin(MODUID, "Paladin", "2.3.0")]
    public class PaladinPlugin : BaseUnityPlugin
    {
        //keeping id the same so it versions over previous paladin
        public const string MODUID = "com.rob.Paladin";
         
        public static PaladinPlugin instance;

        public static ManualLogSource logger;
        
        public static GameObject characterPrefab;

        public GameObject doppelganger;

        // clone this material to make our own with proper shader/properties
        public static Material commandoMat;

        public static readonly Color characterColor = new Color(0.7176f, 0.098039f, 0.098039f); 

        // for scepter upgrades
        public static SkillDef scepterHealDef;
        public static SkillDef scepterTorporDef;
        public static SkillDef scepterWarcryDef;
        public static SkillDef scepterCruelSunDef;
        public static SkillDef scepterCruelSunLegacyDef;

        // for modded item display rules
        public static bool aetheriumInstalled = false;
        public static bool sivsItemsInstalled = false;
        public static bool supplyDropInstalled = false;
        public static bool ancientScepterInstalled = false;

        // ss2 compat
        public static bool starstormInstalled = false;

        // VR compat
        public static bool VREnabled = false;

        // cruel sun canaceling
        public static bool autoSprintInstalled = false;

        // eh
        public static uint claySkinIndex = 4;

        public delegate void OnBarrierAddedDelegate(HealthComponent healthComponent, float amount);
        public static event OnBarrierAddedDelegate GlobalOnBarrierAddedServer;

        public void Awake() {
            instance = this;
            logger = base.Logger;

            Modules.PaladinConfig.ReadConfig();
            if (!PaladinConfig.cursed)
            {
                ConfigButEpic.DisableSection("section debug do not publish");
            }
            StaticValues.InitConfig();

            Modules.Files.Init(Info); //store path to assembly
            Modules.Languages.Init(); //register language file to be read
            Modules.Tokens.Init(); // add tokens to languageAPI (optinally print them)
        }
        
        public void Start() {
            Logger.LogInfo("[Initializing Paladin]");
            //Modules.States.FixStates();y

            gameObject.AddComponent<TestValueManager>();

            // load assets
            Modules.Asset.PopulateAssets();
            // create camera params for our character to use
            Modules.CameraParams.InitializeParams(); 

            // modded item displays
            aetheriumInstalled = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.KomradeSpectre.Aetherium");
            sivsItemsInstalled = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.Sivelos.SivsItems");
            supplyDropInstalled = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.K1454.SupplyDrop");

            starstormInstalled = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.TeamMoonstorm.Starstorm2");

            autoSprintInstalled = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.johnedwa.RTAutoSprintEx");

            //VR stuff
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.DrBibop.VRAPI"))
            {
                Modules.VRCompat.SetupVR();
            }

            //emote
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.weliveinasociety.CustomEmotesAPI"))
            {;
                MemeCompat.Init();
            }


            Modules.Unlockables.RegisterUnlockables(); // add unlockables
            Modules.States.RegisterStates(); // register states

            Modules.Prefabs.CreatePrefabs(); // create body and display prefabs
            characterPrefab = Modules.Prefabs.paladinPrefab; // cache this for other mods to use it
            //todo dlc4 itemdisplays
            //Modules.ItemDisplays.InitializeItemDisplays(); // add item displays(pain)
            Modules.Skills.SetupSkills(Modules.Prefabs.paladinPrefab);
            Modules.Skills.SetupSkills(Modules.Prefabs.lunarKnightPrefab);
            //Modules.Skills.SetupSkills(Modules.Prefabs.nemPaladinPrefab);
            Modules.Survivors.RegisterSurvivors(); // register them into the body catalog
            Modules.DamageTypes.Init();
            Modules.Buffs.RegisterBuffs(); // add and register custom buffs
            Modules.Projectiles.RegisterProjectiles(); // add and register custom projectiles
            Modules.Skins.RegisterSkins(); // add skins
            Modules.Effects.RegisterEffects(); // add and register custom effects
            Modules.DoTs.Init();
            Modules.ProcTypes.Init();

            CreateDoppelganger(); // artifact of vengeance

            //scepter upgrades
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.DestroyedClone.AncientScepter"))
            {
                ancientScepterInstalled = true;
                ScepterSkillSetup();
                ScepterSetup();
            }

            new Modules.ContentPacks().Initialize();

            Hook();

            //todo dlc4 itemdisplays
            //RoR2.ContentManagement.ContentManager.onContentPacksAssigned += LateSetup;
            On.RoR2.EntityStateCatalog.Init += EntityStateCatalog_Init;
            Logger.LogInfo("[Initialized]");
        }

        private void LateSetup(HG.ReadOnlyArray<RoR2.ContentManagement.ReadOnlyContentPack> obj)
        {
            Modules.Projectiles.LateSetup();
            Modules.ItemDisplays.SetItemDisplays();
        }

        private IEnumerator EntityStateCatalog_Init(On.RoR2.EntityStateCatalog.orig_Init orig)
        {
            yield return orig();

            ChildLocator childLocator = Modules.Prefabs.paladinPrefab.GetComponentInChildren<ChildLocator>();
            ReplaceVFXMaterials(childLocator);
        }

        public static void ReplaceVFXMaterials(ChildLocator childLocator)
        {
            // this is some godawful code but i'm not sure how else to do this.

            Material circleMat = UnityEngine.Object.Instantiate(EntityStates.GolemMonster.ChargeLaser.effectPrefab.transform.Find("Particles").Find("Glow").GetComponent<ParticleSystemRenderer>().material);

            childLocator.FindChild("HealChannelEffect").Find("Orbs").Find("MagicCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("HealChannelEffect").Find("Orbs").Find("MagicCircle").Find("BigCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("HealChannelEffect").Find("Orbs").Find("MagicCircle").Find("MagicCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("HealChannelEffect").Find("Orbs").Find("MagicCircle").Find("MagicCircle2").Find("BigCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;

            childLocator.FindChild("ScepterHealChannelEffect").Find("Orbs").Find("MagicCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("ScepterHealChannelEffect").Find("Orbs").Find("MagicCircle").Find("BigCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("ScepterHealChannelEffect").Find("Orbs").Find("MagicCircle").Find("MagicCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("ScepterHealChannelEffect").Find("Orbs").Find("MagicCircle").Find("MagicCircle2").Find("BigCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;

            childLocator.FindChild("TorporChannelEffect").Find("Lightning").Find("MagicCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("TorporChannelEffect").Find("Lightning").Find("BigCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("TorporChannelEffect").Find("Lightning").Find("MagicCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("TorporChannelEffect").Find("Lightning").Find("MagicCircle2").Find("BigCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;

            childLocator.FindChild("ScepterTorporChannelEffect").Find("Orbs").Find("MagicCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("ScepterTorporChannelEffect").Find("Orbs").Find("MagicCircle").Find("BigCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("ScepterTorporChannelEffect").Find("Orbs").Find("MagicCircle").Find("MagicCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("ScepterTorporChannelEffect").Find("Orbs").Find("MagicCircle").Find("MagicCircle2").Find("BigCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;

            childLocator.FindChild("WarcryChannelEffect").Find("Orbs").Find("MagicCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("WarcryChannelEffect").Find("Orbs").Find("MagicCircle").Find("BigCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("WarcryChannelEffect").Find("Orbs").Find("MagicCircle").Find("MagicCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("WarcryChannelEffect").Find("Orbs").Find("MagicCircle").Find("MagicCircle2").Find("BigCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;

            childLocator.FindChild("ScepterWarcryChannelEffect").Find("Orbs").Find("MagicCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("ScepterWarcryChannelEffect").Find("Orbs").Find("MagicCircle").Find("BigCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("ScepterWarcryChannelEffect").Find("Orbs").Find("MagicCircle").Find("MagicCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;
            childLocator.FindChild("ScepterWarcryChannelEffect").Find("Orbs").Find("MagicCircle").Find("MagicCircle2").Find("BigCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;

            //childLocator.FindChild("SpawnEffect").Find("MagicCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
            if (!VREnabled)
            {
                childLocator.FindChild("SpawnEffect").Find("MagicCircle").Find("BigCircle").GetComponent<ParticleSystemRenderer>().material = circleMat;
                childLocator.FindChild("SpawnEffect").Find("MagicCircle").Find("BigCircle").Find("BigCircle2").GetComponent<ParticleSystemRenderer>().material = circleMat;
            }
        }


        [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
        private void ScepterSetup()
        {
            AncientScepter.AncientScepterItem.instance.RegisterScepterSkill(scepterHealDef, "RobPaladinBody", SkillSlot.Special, 0);
            AncientScepter.AncientScepterItem.instance.RegisterScepterSkill(scepterTorporDef, "RobPaladinBody", SkillSlot.Special, 1);
            AncientScepter.AncientScepterItem.instance.RegisterScepterSkill(scepterWarcryDef, "RobPaladinBody", SkillSlot.Special, 2);
            AncientScepter.AncientScepterItem.instance.RegisterScepterSkill(scepterCruelSunDef, "RobPaladinBody", SkillSlot.Special, 3);
            if (Modules.PaladinConfig.legacyCruelSun.Value) {
                AncientScepter.AncientScepterItem.instance.RegisterScepterSkill(scepterCruelSunLegacyDef, "RobPaladinBody", SkillSlot.Special, 4);
            }
        }

        private void Hook()
        {
            R2API.RecalculateStatsAPI.GetStatCoefficients += RecalculateStatsAPI_GetStatCoefficients; 
            On.RoR2.CharacterModel.UpdateOverlays += CharacterModel_UpdateOverlays;
            On.RoR2.CharacterMaster.OnInventoryChanged += CharacterMaster_OnInventoryChanged;
            On.RoR2.GlobalEventManager.OnHitEnemy += GlobalEventManager_OnHitEnemy;

            // skill animations
            On.EntityStates.GlobalSkills.LunarNeedle.FireLunarNeedle.OnEnter += PlayVisionsAnimation;
            On.EntityStates.GlobalSkills.LunarNeedle.ChargeLunarSecondary.PlayChargeAnimation += PlayChargeLunarAnimation;
            On.EntityStates.GlobalSkills.LunarNeedle.ThrowLunarSecondary.PlayThrowAnimation += PlayThrowLunarAnimation;
            On.EntityStates.GlobalSkills.LunarDetonator.Detonate.OnEnter += PlayRuinAnimation;

            if (Modules.PaladinConfig.falseSonSecondary)
            {
                On.EntityStates.FalseSon.LunarSpikes.OnEnter += LunarSpikes_OnEnter;
                On.EntityStates.FalseSon.LunarSpikes.FireLunarSpike += LunarSpikes_FireLunarSpike;

                On.EntityStates.FalseSon.LunarStake.OnEnter += LunarStake_OnEnter;
                On.EntityStates.FalseSon.LunarStake.OnExit += LunarStake_OnExit;
            }

            On.RoR2.CharacterSpeech.BrotherSpeechDriver.DoInitialSightResponse += BrotherSpeechDriver_DoInitialSightResponse;
            On.RoR2.CharacterSpeech.FalseSonBossSpeechDriver.DoInitialSightResponse += FalseSonBossSpeechDriver_DoInitialSightResponse;
            On.RoR2.CharacterSpeech.BrotherSpeechDriver.OnBodyKill += BrotherSpeechDriver_OnBodyKill;

            // this is fucking ridiculous
            //On.RoR2.UI.HUD.Awake += HUDAwake;

            On.RoR2.HealthComponent.TakeDamageProcess += HealthComponent_TakeDamageProcess;
            On.RoR2.StrengthenBurnUtils.CheckDotForUpgrade += StrengthenBurnUtils_CheckDotForUpgrade;

            On.RoR2.HealthComponent.AddBarrier += HealthComponent_AddBarrier;
        }

        private void HealthComponent_AddBarrier(On.RoR2.HealthComponent.orig_AddBarrier orig, HealthComponent self, float value)
        {
            GlobalOnBarrierAddedServer?.Invoke(self, value);
            orig(self, value);
        }

        private void LunarStake_OnExit(On.EntityStates.FalseSon.LunarStake.orig_OnExit orig, EntityStates.FalseSon.LunarStake self)
        {
            if (self != null && self.characterBody && self.characterBody.baseNameToken == "PALADIN_NAME")
            {
                self.PlayCrossfade("Gesture, Override", "CastRuin", "Ruin.playbackRate", 0.75f, 0.05f);
                Util.PlaySound("PaladinFingerSnap", self.gameObject);
                self.StartAimMode(self.duration + 0.5f);
            }
            orig(self);
        }

        private void LunarStake_OnEnter(On.EntityStates.FalseSon.LunarStake.orig_OnEnter orig, EntityStates.FalseSon.LunarStake self)
        {
            if (self != null && self.characterBody && self.characterBody.baseNameToken == "PALADIN_NAME")
            {
                self.muzzleString = "HandL";
                self.PlayCrossfade("Gesture, Override", "ChargeSpell", "Spell.playbackRate", 0.2f, 0.05f);
            }
            orig(self);
        }

        private void LunarSpikes_OnEnter(On.EntityStates.FalseSon.LunarSpikes.orig_OnEnter orig, EntityStates.FalseSon.LunarSpikes self)
        {
            if (self != null && self.characterBody && self.characterBody.baseNameToken == "PALADIN_NAME")
            {
                self.muzzleString = "HandL";
            }
            orig(self);
        }

        private void LunarSpikes_FireLunarSpike(On.EntityStates.FalseSon.LunarSpikes.orig_FireLunarSpike orig, EntityStates.FalseSon.LunarSpikes self)
        {
            if (self != null && self.characterBody && self.characterBody.baseNameToken == "PALADIN_NAME")
            {
                self.PlayAnimation("LeftArm, Override", "LunarShard", "LunarShard.playbackRate", 0.5f);
            }
            orig(self);
        }

        private void StrengthenBurnUtils_CheckDotForUpgrade(On.RoR2.StrengthenBurnUtils.orig_CheckDotForUpgrade orig, Inventory inventory, ref InflictDotInfo dotInfo)
        {
            orig(inventory, ref dotInfo);
            CheckForDotUpgrade_CruelSun(inventory, ref dotInfo);
        }

        //even though we call this functuion ourselves, keep it attached to the hook in case something else wants to apply cruel sun burn idk
        public static void CheckForDotUpgrade_CruelSun(Inventory inventory, ref InflictDotInfo dotInfo)
        {
            //manually un-future-proofed repeating the code for ourselves
            if (dotInfo.dotIndex == DoTs.FuckingCruelSunBurn)
            {
                int itemCountEffective = inventory.GetItemCountEffective(DLC1Content.Items.StrengthenBurn);
                CharacterBody component = dotInfo.victimObject.GetComponent<CharacterBody>();
                bool oiled = component != null && component.HasBuff(DLC2Content.Buffs.Oiled);
                if (itemCountEffective > 0 || oiled)
                {
                    dotInfo.preUpgradeDotIndex = new DotController.DotIndex?(dotInfo.dotIndex);
                    dotInfo.dotIndex = DoTs.FuckingCruelSunBurnStrengthened;
                    float num = (float)(1 + 3 * (oiled ? (1 + itemCountEffective) : itemCountEffective));
                    dotInfo.damageMultiplier *= num;
                    //dotInfo.totalDamage *= num; totalDamage stretches the DPS over a longer course of time so let us avoid that so as to not tank our DPS
                }
            }
        }

        private void HealthComponent_TakeDamageProcess(On.RoR2.HealthComponent.orig_TakeDamageProcess orig, HealthComponent self, DamageInfo damageInfo)
        {
            //thanks starstorm frens
            bool triggerGougeProc = false;
            if (NetworkServer.active && self)
            {
                if ((damageInfo.dotIndex == DoTs.FuckingCruelSunBurn || damageInfo.dotIndex == DoTs.FuckingCruelSunBurnStrengthened) && self.alive)
                {
                    damageInfo.procCoefficient = 0.2f;
                    triggerGougeProc = true;
                    if (damageInfo.attacker)
                    {
                        CharacterBody attackerBody = damageInfo.attacker.GetComponent<CharacterBody>();
                        if (attackerBody)
                        {
                            damageInfo.crit = Util.CheckRoll(attackerBody.crit, attackerBody.master);
                            //don't trigger items on teammates, as funny as that is
                            if (attackerBody == self.body || !FriendlyFireManager.ShouldDirectHitProceed(self, attackerBody.teamComponent.teamIndex))
                            {
                                triggerGougeProc = false;
                            }
                        }
                    }
                }

                if (triggerGougeProc)
                {
                    DamageTypeCombo damageType = damageInfo.damageType;
                    damageType.damageSource = DamageSource.Special;
                    damageType |= DamageTypeExtended.FireNoIgnite;
                    damageInfo.damageType = damageType;
                }
            }

            bool addingBuff = false;

            if (damageInfo.damageType.HasModdedDamageType(DamageTypes.LunarKaboom))
            {
                if (damageInfo.attacker)
                {
                    damageInfo.damageType = DamageTypeCombo.GenericSecondary;

                    // apply stacks of whatever the fuck
                    addingBuff = true;
                }
            }

            orig(self, damageInfo);

            if (NetworkServer.active && !damageInfo.rejected && self && self.alive)
            {
                if (triggerGougeProc)
                {
                    GlobalEventManager.instance.OnHitEnemy(damageInfo, self.gameObject);
                }

                if (addingBuff && self.body)
                {
                    self.body.AddBuff(Modules.Buffs.lunarKablowBuff);
                    if (self.body.GetBuffCount(Modules.Buffs.lunarKablowBuff) >= 6)
                    {
                        if (!self.body.HasBuff(Modules.Buffs.lunarKablowReadyBuff)) self.body.AddBuff(Modules.Buffs.lunarKablowReadyBuff);
                    }
                }

                int kaboomBuffCount = self.body.GetBuffCount(Buffs.lunarKablowBuff);
                if (self.body && !addingBuff && kaboomBuffCount > 0 && damageInfo.damageType.IsDamageSourceSkillBased)
                {
                    CharacterBody attackerBody = damageInfo.attacker.GetComponent<CharacterBody>();
                    float kaboomDamageAmount = kaboomBuffCount * ((attackerBody.damage * StaticValues.LunarKablowBaseDamageCoeff) + (damageInfo.damage * StaticValues.LunarKablowTotalDamageMultiplier));

                    for (int i = 0; i < kaboomBuffCount; i++)
                    {
                        self.body.RemoveBuff(Modules.Buffs.lunarKablowBuff);
                    }

                    // KABOOM
                    if (self.body.HasBuff(Modules.Buffs.lunarKablowReadyBuff))
                    {
                        self.body.RemoveBuff(Modules.Buffs.lunarKablowReadyBuff);

                        if (damageInfo.attacker)
                        {
                            // projectile or something idk
                            ProjectileManager.instance.FireProjectileServer(new FireProjectileInfo
                            {
                                crit = Util.CheckRoll(attackerBody.crit),
                                damage = kaboomDamageAmount,
                                damageColorIndex = DamageColorIndex.DeathMark,
                                force = 2000f,
                                owner = damageInfo.attacker,
                                position = self.body.mainHurtBox.transform.position,
                                procChainMask = default(ProcChainMask),
                                projectilePrefab = Addressables.LoadAssetAsync<GameObject>("RoR2/DLC1/ElementalRingVoid/ElementalRingVoidBlackHole.prefab").WaitForCompletion(),
                                rotation = self.transform.rotation,
                                speedOverride = 0f,
                                _speedOverride = 0f,
                                useFuseOverride = false,
                                useSpeedOverride = true
                            });
                        }
                    }
                    // KABLOW
                    else
                    {
                        DamageInfo kaboomDamageInfo = new DamageInfo
                        {
                            damage = kaboomDamageAmount,
                            damageColorIndex = DamageColorIndex.WeakPoint,
                            attacker = damageInfo.attacker,
                            crit = damageInfo.crit,
                            damageType = DamageTypeCombo.Generic | damageInfo.damageType.damageSource,
                            position = self.body.corePosition
                        };

                        self.body.healthComponent.TakeDamage(kaboomDamageInfo);
                        GlobalEventManager.instance.OnHitEnemy(damageInfo, self.gameObject);

                        EffectData data = new EffectData
                        {
                            origin = self.body.corePosition,
                        };
                        var effect = Addressables.LoadAssetAsync<GameObject>(RoR2BepInExPack.GameAssetPathsBetter.RoR2_Base_LunarSkillReplacements.LunarDetonatorEffect_prefab).WaitForCompletion();
                        EffectManager.SpawnEffect(effect, data, true);

                    }
                }
            }
        }

        //todo add CruelSunBurn dot type, make CruelSunController do it, and we got cruel sun proccing
        //private void HealthComponent_TakeDamageProcess(On.RoR2.HealthComponent.orig_TakeDamageProcess orig, HealthComponent self, DamageInfo damageInfo)
        //{
        //    if(NetworkServer.active && damageInfo.dotIndex == Modules.Dots.CruelSunBurn && !damageInfo.rejected && self.alive)
        //    {
        //        GlobalEventManager.instance.OnHitEnemy(damageInfo, self.gameObject);
        //    }

        //    orig(self, damageInfo);
        //}

        private void GlobalEventManager_OnHitEnemy(On.RoR2.GlobalEventManager.orig_OnHitEnemy orig, GlobalEventManager self, DamageInfo damageInfo, GameObject victim)
        {
            orig(self, damageInfo, victim);

            if (damageInfo.attacker && damageInfo.procCoefficient >= 1f)
            {
                CharacterBody attackerBody = damageInfo.attacker.GetComponent<CharacterBody>();
                if (attackerBody)
                {
                    if (attackerBody.HasBuff(Modules.Buffs.overchargeBuff))
                    {
                        float damageCoefficient = 0.75f;
                        float damageValue = Util.OnHitProcDamage(damageInfo.damage, attackerBody.damage, damageCoefficient);

                        LightningOrb lightningOrb = new LightningOrb();
                        lightningOrb.origin = damageInfo.position;
                        lightningOrb.damageValue = damageValue;
                        lightningOrb.isCrit = damageInfo.crit;
                        lightningOrb.bouncesRemaining = 3;
                        lightningOrb.teamIndex = attackerBody.teamComponent.teamIndex;
                        lightningOrb.attacker = damageInfo.attacker;
                        lightningOrb.bouncedObjects = new List<HealthComponent>
                            {
                                victim.GetComponent<HealthComponent>()
                            };
                        lightningOrb.procChainMask = damageInfo.procChainMask;
                        lightningOrb.procChainMask.AddProc(ProcType.ChainLightning);
                        lightningOrb.procCoefficient = 0f;
                        lightningOrb.lightningType = LightningOrb.LightningType.Loader;
                        lightningOrb.damageColorIndex = DamageColorIndex.Default;
                        lightningOrb.range += 6f;
                        HurtBox hurtBox = lightningOrb.PickNextTarget(damageInfo.position);
                        if (hurtBox)
                        {
                            lightningOrb.target = hurtBox;
                            OrbManager.instance.AddOrb(lightningOrb);
                        }
                    }
                }
            }
        }

        private void BrotherSpeechDriver_OnBodyKill(On.RoR2.CharacterSpeech.BrotherSpeechDriver.orig_OnBodyKill orig, RoR2.CharacterSpeech.BrotherSpeechDriver self, DamageReport damageReport)
        {
            if (damageReport.victimBody)
            {
                if (damageReport.victimBodyIndex == BodyCatalog.FindBodyIndex(Modules.Prefabs.paladinPrefab))
                {
                    RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo[] responsePool = new RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo[]
                    {
                    new RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo
                    {
                        duration = 1f,
                        maxWait = 4f,
                        mustPlay = true,
                        priority = 0f,
                        token = "BROTHER_KILL_PALADIN_1"
                    },
                    new RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo
                    {
                        duration = 1f,
                        maxWait = 4f,
                        mustPlay = true,
                        priority = 0f,
                        token = "BROTHER_KILL_PALADIN_2"
                    },
                    new RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo
                    {
                        duration = 1f,
                        maxWait = 4f,
                        mustPlay = true,
                        priority = 0f,
                        token = "BROTHER_KILL_PALADIN_3"
                    }
                    };

                    self.SendReponseFromPool(responsePool);
                }
            }

            orig(self, damageReport);
        }

        private void BrotherSpeechDriver_DoInitialSightResponse(On.RoR2.CharacterSpeech.BrotherSpeechDriver.orig_DoInitialSightResponse orig, RoR2.CharacterSpeech.BrotherSpeechDriver self)
        {
            bool isThereAPaladin = false;

            ReadOnlyCollection<CharacterBody> characterBodies = CharacterBody.readOnlyInstancesList;
            for (int i = 0; i < characterBodies.Count; i++)
            {
                BodyIndex bodyIndex = characterBodies[i].bodyIndex;
                isThereAPaladin |= (bodyIndex == BodyCatalog.FindBodyIndex(Modules.Prefabs.paladinPrefab));
            }

            if (isThereAPaladin)
            {
                RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo[] responsePool = new RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo[]
                {
                    new RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo
                    {
                        duration = 1f,
                        maxWait = 4f,
                        mustPlay = true,
                        priority = 0f,
                        token = "BROTHER_SEE_PALADIN_1"
                    },
                    new RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo
                    {
                        duration = 1f,
                        maxWait = 4f,
                        mustPlay = true,
                        priority = 0f,
                        token = "BROTHER_SEE_PALADIN_2"
                    },
                    new RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo
                    {
                        duration = 1f,
                        maxWait = 4f,
                        mustPlay = true,
                        priority = 0f,
                        token = "BROTHER_SEE_PALADIN_3"
                    }
                };

                self.SendReponseFromPool(responsePool);
            }

            orig(self);
        }

        private void FalseSonBossSpeechDriver_DoInitialSightResponse(On.RoR2.CharacterSpeech.FalseSonBossSpeechDriver.orig_DoInitialSightResponse orig, RoR2.CharacterSpeech.FalseSonBossSpeechDriver self)
        {
            bool isThereAPaladin = false;

            ReadOnlyCollection<CharacterBody> characterBodies = CharacterBody.readOnlyInstancesList;
            for (int i = 0; i < characterBodies.Count; i++)
            {
                BodyIndex bodyIndex = characterBodies[i].bodyIndex;
                isThereAPaladin |= (bodyIndex == BodyCatalog.FindBodyIndex(Modules.Prefabs.paladinPrefab));
            }

            if (isThereAPaladin)
            {
                RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo[] responsePool = new RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo[]
                {
                    new RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo
                    {
                        duration = 1f,
                        maxWait = 4f,
                        mustPlay = true,
                        priority = 0f,
                        token = "FALSESON_SEE_PALADIN_1"
                    },
                    new RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo
                    {
                        duration = 1f,
                        maxWait = 4f,
                        mustPlay = true,
                        priority = 0f,
                        token = "FALSESON_SEE_PALADIN_2"
                    },
                    new RoR2.CharacterSpeech.CharacterSpeechController.SpeechInfo
                    {
                        duration = 1f,
                        maxWait = 4f,
                        mustPlay = true,
                        priority = 0f,
                        token = "FALSESON_SEE_PALADIN_3"
                    }
                };

                self.SendReponseFromPool(responsePool);
            }

            orig(self);
        }
        private void PlayVisionsAnimation(On.EntityStates.GlobalSkills.LunarNeedle.FireLunarNeedle.orig_OnEnter orig, EntityStates.GlobalSkills.LunarNeedle.FireLunarNeedle self)
        {
            orig(self);

            if (self.characterBody.baseNameToken == "PALADIN_NAME")
            {
                self.PlayAnimation("Gesture, Override", "FireVisions", "Visions.playbackRate", self.duration  * 5f);
            }
        }

        private void PlayChargeLunarAnimation(On.EntityStates.GlobalSkills.LunarNeedle.ChargeLunarSecondary.orig_PlayChargeAnimation orig, EntityStates.GlobalSkills.LunarNeedle.ChargeLunarSecondary self)
        {
            if (self.characterBody.baseNameToken == "PALADIN_NAME")
            {
                self.PlayCrossfade("Gesture, Override", "ChargeLunarSecondary", "LunarSecondary.playbackRate", self.duration * 0.5f, 0.05f);
            }
            else
            {
                orig(self);
            }
        }

        private void PlayThrowLunarAnimation(On.EntityStates.GlobalSkills.LunarNeedle.ThrowLunarSecondary.orig_PlayThrowAnimation orig, EntityStates.GlobalSkills.LunarNeedle.ThrowLunarSecondary self)
        {
            if (self.characterBody.baseNameToken == "PALADIN_NAME")
            {
                self.PlayAnimation("Gesture, Override", "ThrowLunarSecondary", "LunarSecondary.playbackRate", self.duration);
            } 
            else
            {
                orig(self);
            }
        }

        private void PlayRuinAnimation(On.EntityStates.GlobalSkills.LunarDetonator.Detonate.orig_OnEnter orig, EntityStates.GlobalSkills.LunarDetonator.Detonate self)
        {
            orig(self);

            if (self.characterBody.baseNameToken == "PALADIN_NAME")
            {
                self.PlayCrossfade("Gesture, Override", "CastRuin", "Ruin.playbackRate", self.duration * 0.5f, 0.05f);
                Util.PlaySound("PaladinFingerSnap", self.gameObject);
                self.StartAimMode(self.duration + 0.5f);

                EffectManager.SimpleMuzzleFlash(RoR2.LegacyResourcesAPI.Load<GameObject>("Prefabs/Effects/MuzzleFlashes/MuzzleflashLunarNeedle"), self.gameObject, "HandL", false);
            }
        }

        //todo do math on this
        private void RecalculateStatsAPI_GetStatCoefficients(CharacterBody sender, RecalculateStatsAPI.StatHookEventArgs args)
        {
            if (sender)
            {
                if (sender.HasBuff(Modules.Buffs.blessedBuff))
                {
                    args.baseRegenAdd += StaticValues.regenAmount;
                    args.levelArmorAdd += StaticValues.armorPerLevel;
                    //self.regen += StaticValues.regenAmount + (self.level * 0.6f);
                    //float armorBuff = StaticValues.armorPerLevel * self.level;
                    //self.armor += armorBuff;
                }

                if (sender.HasBuff(Modules.Buffs.warcryBuff))
                {
                    args.baseDamageAdd += StaticValues.warcryDamageMultiplier;
                    args.attackSpeedMultAdd += StaticValues.warcryAttackSpeedBuff;
                    //float damageBuff = StaticValues.warcryDamageMultiplier * self.damage;
                }

                if (sender.HasBuff(Modules.Buffs.scepterWarcryBuff))
                {
                    args.baseDamageAdd += StaticValues.scepterWarcryDamageMultiplier;
                    args.attackSpeedMultAdd += StaticValues.scepterWarcryAttackSpeedBuff;
                    //float damageBuff = StaticValues.scepterWarcryDamageMultiplier * self.damage;
                    //self.attackSpeed += StaticValues.scepterWarcryAttackSpeedBuff;
                }

                if (sender.HasBuff(Modules.Buffs.torporDebuff))
                {
                    args.moveSpeedReductionMultAdd += (1 - StaticValues.torporSlowAmount);
                    args.attackSpeedReductionMultAdd += (1 - StaticValues.torporSlowAmount);
                }

                if (sender.HasBuff(Modules.Buffs.scepterTorporDebuff))
                {
                    args.moveSpeedReductionMultAdd *= (1 - StaticValues.scepterTorporSlowAmount);
                    args.attackSpeedReductionMultAdd += (1 - StaticValues.scepterTorporSlowAmount);
                }

                if (sender.HasBuff(Modules.Buffs.rageBuff)) // i love rage mode !!!
                {
                    args.armorAdd += 100f;
                    args.baseDamageAdd += 1.5f;
                    args.moveSpeedMultAdd += (sender.moveSpeed + 6) / sender.moveSpeed; // i think this does it. it doesn't matter anyway
                    //                                                                                                              Nothing matters anymore.

                    //self.armor += 100f;
                    //self.damage *= 1.5f;
                    //self.moveSpeed += 6f;

                    //todo rage don't do a getcomponent in fuckin recalculatestats
                    //PaladinRageController rageComponent = self.GetComponent<PaladinRageController>();
                    //if (rageComponent)
                    //{
                    //    float regenAmount = rageComponent.currentRegen;
                    //    self.regen += regenAmount;
                    //}
                }
            }
        }

        private void CharacterBody_RecalculateStats(On.RoR2.CharacterBody.orig_RecalculateStats orig, CharacterBody self)
        {
            orig(self);

            if (self)
            {
                if (self.HasBuff(Modules.Buffs.blessedBuff))
                {
                    self.regen += StaticValues.regenAmount + (self.level * 0.6f);
                    float armorBuff = StaticValues.armorPerLevel * self.level;
                    self.armor += armorBuff;
                }

                if (self.HasBuff(Modules.Buffs.warcryBuff))
                {
                    float damageBuff = StaticValues.warcryDamageMultiplier * self.damage;
                    self.damage += damageBuff;
                    self.attackSpeed += StaticValues.warcryAttackSpeedBuff;
                }

                if (self.HasBuff(Modules.Buffs.scepterWarcryBuff))
                {
                    float damageBuff = StaticValues.scepterWarcryDamageMultiplier * self.damage;
                    self.damage += damageBuff;
                    self.attackSpeed += StaticValues.scepterWarcryAttackSpeedBuff;
                }

                //if (self.HasBuff(Modules.Buffs.torporDebuff))
                //{
                //    self.moveSpeed *= (1 - StaticValues.torporSlowAmount);
                //    self.attackSpeed *= (1 - StaticValues.torporSlowAmount);
                //}
                //
                //if (self.HasBuff(Modules.Buffs.scepterTorporDebuff))
                //{
                //    self.moveSpeed *= (1 - StaticValues.scepterTorporSlowAmount);
                //    self.attackSpeed *= (1 - StaticValues.scepterTorporSlowAmount);
                //}

                if (self.HasBuff(Modules.Buffs.rageBuff))
                {
                    self.armor += 100f;
                    self.damage *= 1.5f;
                    self.moveSpeed += 6f;

                    PaladinRageController rageComponent = self.GetComponent<PaladinRageController>();
                    if (rageComponent)
                    {
                        float regenAmount = rageComponent.currentRegen;
                        self.regen += regenAmount;
                    }
                }
            }
        }

        private void CharacterModel_UpdateOverlays(On.RoR2.CharacterModel.orig_UpdateOverlays orig, CharacterModel self)
        {
            orig(self);
            
            if (self)
            {
                if (self.body && self.body.HasBuff(Modules.Buffs.torporDebuff))
                {
                    var torporController = self.body.GetComponent<PaladinTorporTracker>();
                    if (!torporController)
                    {
                        torporController = self.body.gameObject.AddComponent<PaladinTorporTracker>();

                        torporController.Body = self.body;
                        TemporaryOverlayInstance overlay = TemporaryOverlayManager.AddOverlay(self.gameObject);
                        overlay.duration = float.PositiveInfinity;
                        overlay.alphaCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
                        overlay.animateShaderAlpha = true;
                        overlay.destroyComponentOnEnd = true;
                        overlay.originalMaterial = Addressables.LoadAssetAsync<Material>("RoR2/DLC1/EliteVoid/matEliteVoidOverlay.mat").WaitForCompletion();
                        overlay.AddToCharacterModel(self);
                        torporController.Overlay = overlay;
                    }
                }

                if (self.body)
                {
                    if (self.body && self.body.HasBuff(Modules.Buffs.blessedBuff))
                    {
                        var blessingTracker = self.body.GetComponent<PaladinBlessingTracker>();
                        if (!blessingTracker)
                        {
                            blessingTracker = self.body.gameObject.AddComponent<PaladinBlessingTracker>();

                            if (self.body.baseNameToken != "PALADIN_NAME")
                            {
                                TemporaryOverlayInstance overlay2 = TemporaryOverlayManager.AddOverlay(self.gameObject);
                                overlay2.duration = 1f;
                                overlay2.alphaCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
                                overlay2.animateShaderAlpha = true;
                                overlay2.destroyComponentOnEnd = true;
                                overlay2.originalMaterial = Modules.Asset.blessingMat2;
                                overlay2.AddToCharacterModel(self);
                            }
                            else
                            {
                                TemporaryOverlayInstance overlay2 = TemporaryOverlayManager.AddOverlay(self.gameObject);
                                overlay2.duration = 1f;
                                overlay2.alphaCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
                                overlay2.animateShaderAlpha = true;
                                overlay2.destroyComponentOnEnd = true;
                                overlay2.originalMaterial = Modules.Asset.blessingMat2;
                                overlay2.AddToCharacterModel(self);

                                Util.PlaySound(Modules.Sounds.SwordActive, self.gameObject);
                            }

                            blessingTracker.Body = self.body;
                            TemporaryOverlayInstance overlay = TemporaryOverlayManager.AddOverlay(self.gameObject);
                            overlay.duration = self.body.baseNameToken == "PALADIN_NAME" ? 5f : float.PositiveInfinity;
                            overlay.alphaCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
                            overlay.animateShaderAlpha = true;
                            overlay.destroyComponentOnEnd = true;
                            overlay.originalMaterial = Modules.Asset.blessingMat;
                            overlay.AddToCharacterModel(self);
                            blessingTracker.Overlay = overlay;
                        }
                    }
                }

                if (self.body && self.body.HasBuff(Modules.Buffs.rageBuff))
                {
                    var rageTracker = self.body.GetComponent<PaladinRageTracker>();
                    if (!rageTracker)
                    {
                        rageTracker = self.body.gameObject.AddComponent<PaladinRageTracker>();

                        rageTracker.Body = self.body;
                        TemporaryOverlayInstance overlay = TemporaryOverlayManager.AddOverlay(self.gameObject);
                        overlay.duration = float.PositiveInfinity;
                        overlay.alphaCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
                        overlay.animateShaderAlpha = true;
                        overlay.destroyComponentOnEnd = true;
                        overlay.originalMaterial = RoR2.LegacyResourcesAPI.Load<Material>("Materials/matMercEvisTarget");
                        overlay.AddToCharacterModel(self);
                        rageTracker.Overlay = overlay;
                    }
                }
            }
        }

        private void CharacterMaster_OnInventoryChanged(On.RoR2.CharacterMaster.orig_OnInventoryChanged orig, CharacterMaster self)
        {
            orig(self);

            if (self.hasBody)
            {
                if (self.GetBody().baseNameToken == "PALADIN_NAME")
                {
                    Misc.PaladinSwordController swordComponent = self.GetBody().GetComponent<Misc.PaladinSwordController>();
                    if (swordComponent)
                    {
                        swordComponent.CheckInventory();
                    }
                }
            }
        }

        private void SceneDirector_Start(On.RoR2.SceneDirector.orig_Start orig, SceneDirector self)
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "arena")
            {
                //check if any paladin has beads of fealty
                bool hasBeads = false;
                for (int i = 0; i < CharacterMaster.readOnlyInstancesList.Count; i++)
                {
                    if (CharacterMaster.readOnlyInstancesList[i].bodyPrefab.GetComponent<CharacterBody>().baseNameToken == "PALADIN_NAME" &&  CharacterMaster.readOnlyInstancesList[i].inventory.GetItemCount(RoR2Content.Items.LunarTrinket) > 0)
                    {
                        hasBeads = true;
                        break;
                    }
                }
                
                if (hasBeads)
                {
                    //destroy environment
                    GameObject.Destroy(GameObject.Find("HOLDER: Nullifier Props").gameObject);
                    GameObject.Destroy(GameObject.Find("HOLDER: Misc Props").gameObject);
                    GameObject.Destroy(GameObject.Find("HOLDER: Terrain").gameObject);
                    GameObject.Destroy(GameObject.Find("HOLDER: Ruins").gameObject);
                    GameObject.Destroy(GameObject.Find("HOLDER: Small Trees").gameObject);
                    GameObject.Destroy(GameObject.Find("HOLDER: Artifact Formula").gameObject);
                    GameObject.Destroy(GameObject.Find("HOLDER: Rocks").gameObject);
                    //GameObject.Destroy(GameObject.Find("FOLIAGE: Skybox Kelp Trees").gameObject);
                    GameObject.Destroy(GameObject.Find("ArenaBoulderFix").gameObject);
                    GameObject.Destroy(GameObject.Find("PortalArena").gameObject);
                    GameObject.Find("ArenaMissionController").transform.Find("PPSick").gameObject.SetActive(false);

                    GameObject.Destroy(GameObject.Find("ArenaMissionController").transform.Find("NullSafeZone (1)").gameObject);
                    GameObject.Destroy(GameObject.Find("ArenaMissionController").transform.Find("NullSafeZone (2)").gameObject);
                    GameObject.Destroy(GameObject.Find("ArenaMissionController").transform.Find("NullSafeZone (3)").gameObject);
                    GameObject.Destroy(GameObject.Find("ArenaMissionController").transform.Find("NullSafeZone (4)").gameObject);
                    GameObject.Destroy(GameObject.Find("ArenaMissionController").transform.Find("NullSafeZone (5)").gameObject);
                    GameObject.Destroy(GameObject.Find("ArenaMissionController").transform.Find("NullSafeZone (6)").gameObject);
                    GameObject.Destroy(GameObject.Find("ArenaMissionController").transform.Find("NullSafeZone (7)").gameObject);
                    GameObject.Destroy(GameObject.Find("ArenaMissionController").transform.Find("NullSafeZone (8)").gameObject);
                    GameObject.Destroy(GameObject.Find("ArenaMissionController").transform.Find("NullSafeZone (9)").gameObject);

                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("ShrineCombat").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").Find("WPPlatform2Barrier").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").Find("WPPlatform2Barrier (1)").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").Find("WPPlatform2Barrier (2)").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").Find("WPPlatform2Barrier (3)").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").Find("WPPlatform2Barrier (4)").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").Find("WPPlatform2Barrier (5)").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").Find("WPPlatform2Barrier (6)").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").Find("WPPlatform2Barrier (7)").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").Find("ArenaBarrier").Find("ArenaBarrierCenter").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").Find("ArenaBarrier (1)").Find("ArenaBarrierCenter").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").Find("ArenaBarrier (2)").Find("ArenaBarrierCenter").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").Find("ArenaBarrier (3)").Find("ArenaBarrierCenter").gameObject.SetActive(true);

                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("ShrineCombat").localPosition = new Vector3(-84, 112, -6);
                    GameObject.Find("HOLDER: Ruins and Gameplay Zones").transform.Find("WPPlatform2").localPosition = new Vector3(-84, 84, -6);

                    GameObject.Find("HOLDER: Lighting, Effects, Wind, etc").transform.Find("ArenaSkybox").Find("CameraRelative").Find("Dust").gameObject.SetActive(false);
                    GameObject.Find("HOLDER: Lighting, Effects, Wind, etc").transform.Find("ArenaSkybox").Find("CameraRelative").Find("Weather (Locked Position/Rotation").Find("Embers").gameObject.SetActive(true);
                    GameObject.Find("HOLDER: Lighting, Effects, Wind, etc").transform.Find("ArenaSkybox").Find("CameraRelative").Find("Weather (Locked Position/Rotation").Find("GiantDust?").gameObject.SetActive(true);

                    foreach (SpawnPoint i in FindObjectsOfType<SpawnPoint>())
                    {
                        i.transform.position = new Vector3(-84, 103, 32);
                    };

                    GameObject.Find("ArenaMissionController").GetComponent<ArenaMissionController>().enabled = false;
                }
            }

            orig(self);
        }

        #region HUD
        internal static void HUDAwake(On.RoR2.UI.HUD.orig_Awake orig, HUD self)
        {
            orig(self);

            Misc.RageHUD rageHud = self.gameObject.AddComponent<Misc.RageHUD>();

            GameObject rageGauge = UnityEngine.Object.Instantiate<GameObject>(Modules.Asset.mainAssetBundle.LoadAsset<GameObject>("RageGauge"), self.transform.Find("MainContainer").Find("MainUIArea").Find("SpringCanvas").Find("BottomLeftCluster"));
            rageGauge.GetComponent<RectTransform>().localPosition = Vector3.zero;
            rageGauge.GetComponent<RectTransform>().anchoredPosition = new Vector3(0, -147.8f);
            rageGauge.GetComponent<RectTransform>().localScale = new Vector3(0.72f, 0.15f, 1f);
            rageHud.rageGauge = rageGauge;
            rageHud.rageFill = rageGauge.transform.Find("GaugeFill").gameObject.GetComponent<Image>();
        }
        #endregion

        private void CreateDoppelganger()
        {
            doppelganger = PrefabAPI.InstantiateClone(RoR2.LegacyResourcesAPI.Load<GameObject>("Prefabs/CharacterMasters/MercMonsterMaster"), "PaladinMonsterMaster");
            doppelganger.GetComponent<CharacterMaster>().bodyPrefab = Modules.Prefabs.paladinPrefab;

            Modules.Prefabs.masterPrefabs.Add(doppelganger);
        }

        private void ScepterSkillSetup()
        {
            Modules.States.AddState(typeof(States.Spell.ScepterChannelHealZone));
            Modules.States.AddState(typeof(States.Spell.ScepterCastHealZone));

            scepterHealDef = ScriptableObject.CreateInstance<SkillDef>();
            scepterHealDef.activationState = new SerializableEntityStateType(typeof(States.Spell.ScepterChannelHealZone));
            scepterHealDef.activationStateMachineName = "Weapon";
            scepterHealDef.baseMaxStock = 1;
            scepterHealDef.baseRechargeInterval = 18f;
            scepterHealDef.beginSkillCooldownOnSkillEnd = true;
            scepterHealDef.canceledFromSprinting = false;
            scepterHealDef.fullRestockOnAssign = true;
            scepterHealDef.interruptPriority = InterruptPriority.Skill;
            scepterHealDef.resetCooldownTimerOnUse = false;
            scepterHealDef.isCombatSkill = false;
            scepterHealDef.mustKeyPress = false;
            scepterHealDef.cancelSprintingOnActivation = true;
            scepterHealDef.rechargeStock = 1;
            scepterHealDef.requiredStock = 1;
            scepterHealDef.stockToConsume = 1;
            scepterHealDef.icon = Modules.Asset.icon4S;
            scepterHealDef.skillDescriptionToken = "PALADIN_SPECIAL_SCEPTERHEALZONE_DESCRIPTION";
            scepterHealDef.skillName = "PALADIN_SPECIAL_SCEPTERHEALZONE_NAME";
            scepterHealDef.skillNameToken = "PALADIN_SPECIAL_SCEPTERHEALZONE_NAME";

            Modules.Skills.skillDefs.Add(scepterHealDef);

            Modules.States.AddState(typeof(States.Spell.ScepterChannelTorpor));
            Modules.States.AddState(typeof(States.Spell.ScepterCastTorpor));

            scepterTorporDef = ScriptableObject.CreateInstance<SkillDef>();
            scepterTorporDef.activationState = new SerializableEntityStateType(typeof(States.Spell.ScepterChannelTorpor));
            scepterTorporDef.activationStateMachineName = "Weapon";
            scepterTorporDef.baseMaxStock = 1;
            scepterTorporDef.baseRechargeInterval = 18f;
            scepterTorporDef.beginSkillCooldownOnSkillEnd = true;
            scepterTorporDef.canceledFromSprinting = true;
            scepterTorporDef.fullRestockOnAssign = true;
            scepterTorporDef.interruptPriority = InterruptPriority.Skill;
            scepterTorporDef.resetCooldownTimerOnUse = false;
            scepterTorporDef.isCombatSkill = false;
            scepterTorporDef.mustKeyPress = false;
            scepterTorporDef.cancelSprintingOnActivation = true;
            scepterTorporDef.rechargeStock = 1;
            scepterTorporDef.requiredStock = 1;
            scepterTorporDef.stockToConsume = 1;
            scepterTorporDef.icon = Modules.Asset.icon4bS;
            scepterTorporDef.skillDescriptionToken = "PALADIN_SPECIAL_SCEPTERTORPOR_DESCRIPTION";
            scepterTorporDef.skillName = "PALADIN_SPECIAL_SCEPTERTORPOR_NAME";
            scepterTorporDef.skillNameToken = "PALADIN_SPECIAL_SCEPTERTORPOR_NAME";
            scepterTorporDef.keywordTokens = new string[] {
                "KEYWORD_TORPOR"
            };

            Modules.Skills.skillDefs.Add(scepterTorporDef);

            Modules.States.AddState(typeof(States.Spell.ScepterChannelWarcry));
            Modules.States.AddState(typeof(States.Spell.ScepterCastWarcry));

            scepterWarcryDef = ScriptableObject.CreateInstance<SkillDef>();
            scepterWarcryDef.activationState = new SerializableEntityStateType(typeof(States.Spell.ScepterChannelWarcry));
            scepterWarcryDef.activationStateMachineName = "Weapon";
            scepterWarcryDef.baseMaxStock = 1;
            scepterWarcryDef.baseRechargeInterval = 18f;
            scepterWarcryDef.beginSkillCooldownOnSkillEnd = true;
            scepterWarcryDef.canceledFromSprinting = true;
            scepterWarcryDef.fullRestockOnAssign = true;
            scepterWarcryDef.interruptPriority = InterruptPriority.Skill;
            scepterWarcryDef.resetCooldownTimerOnUse = false;
            scepterWarcryDef.isCombatSkill = false;
            scepterWarcryDef.mustKeyPress = false;
            scepterWarcryDef.cancelSprintingOnActivation = true;
            scepterWarcryDef.rechargeStock = 1;
            scepterWarcryDef.requiredStock = 1;
            scepterWarcryDef.stockToConsume = 1;
            scepterWarcryDef.icon = Modules.Asset.icon4cS;
            scepterWarcryDef.skillDescriptionToken = "PALADIN_SPECIAL_SCEPTERWARCRY_DESCRIPTION";
            scepterWarcryDef.skillName = "PALADIN_SPECIAL_SCEPTERWARCRY_NAME";
            scepterWarcryDef.skillNameToken = "PALADIN_SPECIAL_SCEPTERWARCRY_NAME";

            Modules.Skills.skillDefs.Add(scepterWarcryDef);

            scepterCruelSunDef = ScriptableObject.CreateInstance<SkillDef>();
            scepterCruelSunDef.activationState = new SerializableEntityStateType(typeof(PaladinMod.States.Spell.ScepterChannelCruelSun));
            scepterCruelSunDef.activationStateMachineName = "Weapon";
            scepterCruelSunDef.baseMaxStock = 1;
            scepterCruelSunDef.baseRechargeInterval = 40f;
            scepterCruelSunDef.beginSkillCooldownOnSkillEnd = true;
            scepterCruelSunDef.canceledFromSprinting = true;
            scepterCruelSunDef.fullRestockOnAssign = true;
            scepterCruelSunDef.interruptPriority = InterruptPriority.Skill;
            scepterCruelSunDef.resetCooldownTimerOnUse = false;
            scepterCruelSunDef.isCombatSkill = true;
            scepterCruelSunDef.mustKeyPress = true;
            scepterCruelSunDef.cancelSprintingOnActivation = true;
            scepterCruelSunDef.rechargeStock = 1;
            scepterCruelSunDef.requiredStock = 1;
            scepterCruelSunDef.stockToConsume = 1;
            scepterCruelSunDef.icon = Modules.Asset.icon4dS;
            scepterCruelSunDef.skillDescriptionToken = "PALADIN_SPECIAL_SCEPSUN_DESCRIPTION";
            scepterCruelSunDef.skillName = "PALADIN_SPECIAL_SCEPSUN_NAME";
            scepterCruelSunDef.skillNameToken = "PALADIN_SPECIAL_SCEPSUN_NAME";
            scepterCruelSunDef.keywordTokens = new string[] {
                "KEYWORD_OVERHEAT"
            };

            Modules.Skills.skillDefs.Add(scepterCruelSunDef);

            scepterCruelSunLegacyDef = ScriptableObject.CreateInstance<SkillDef>(); 
            scepterCruelSunLegacyDef.activationState = new SerializableEntityStateType(typeof(PaladinMod.States.Spell.ScepterChannelCruelSunOld));
            scepterCruelSunLegacyDef.activationStateMachineName = "Weapon";
            scepterCruelSunLegacyDef.baseMaxStock = 1; 
            scepterCruelSunLegacyDef.baseRechargeInterval = 40f;
            scepterCruelSunLegacyDef.beginSkillCooldownOnSkillEnd = true;
            scepterCruelSunLegacyDef.canceledFromSprinting = false;
            scepterCruelSunLegacyDef.fullRestockOnAssign = true;
            scepterCruelSunLegacyDef.interruptPriority = InterruptPriority.Skill;
            scepterCruelSunLegacyDef.resetCooldownTimerOnUse = false;
            scepterCruelSunLegacyDef.isCombatSkill = true;
            scepterCruelSunLegacyDef.mustKeyPress = true;
            scepterCruelSunLegacyDef.cancelSprintingOnActivation = true;
            scepterCruelSunLegacyDef.rechargeStock = 1;
            scepterCruelSunLegacyDef.requiredStock = 1;
            scepterCruelSunLegacyDef.stockToConsume = 1;
            scepterCruelSunLegacyDef.icon = Modules.Asset.icon4dS;
            scepterCruelSunLegacyDef.skillDescriptionToken = "PALADIN_SPECIAL_SCEPSUN_LEGACY_DESCRIPTION";
            scepterCruelSunLegacyDef.skillName = "PALADIN_SPECIAL_SCEPSUN_LEGACY_NAME";
            scepterCruelSunLegacyDef.skillNameToken = "PALADIN_SPECIAL_SCEPSUN_LEGACY_NAME";
            scepterCruelSunLegacyDef.keywordTokens = null;

            Modules.Skills.skillDefs.Add(scepterCruelSunLegacyDef);
        }

        #region VR Compat
        public static bool IsLocalVRPlayer(CharacterBody body)
        {
            return VREnabled && body == LocalUserManager.GetFirstLocalUser().cachedBody;
        }
        #endregion
    }
}