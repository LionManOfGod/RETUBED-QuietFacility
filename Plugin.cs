using BepInEx;
using BepInEx.Configuration;
using Footlong;
using Footlong.AI;
using Footlong.Content;
using Role = Footlong.Content.SosigProfile.TagSosigRole;
using Family = Footlong.Content.SosigProfile.TagSosigFamily;
using UnityEngine;
using HarmonyLib;
using FMOD.Studio;
using System.Collections.Generic;
using ConfigPage = Footlong.VendOS.ConfiguR.ConfiguR;

namespace QuietFacility
{
    [BepInPlugin("local.retubed.quietfacility", "Quiet Facility", "1.3.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        const string Id = "local.retubed.quietfacility";
        static ConfigEntry<bool> power;
        internal static bool On => power == null || power.Value;

        void Awake()
        {
            power = Config.Bind("General", "On", true, "Off gives the game's own music.");
            ConfigPage.PortPagesRequested += Add;
            new Harmony("local.retubed.quietfacility").PatchAll(typeof(Plugin).Assembly);
            Logger.LogInfo("Facility music ready");
        }

        void OnDestroy() => ConfigPage.PortPagesRequested -= Add;

        static void Add(ConfigPage page)
        {
            if (page.PortTabs.ContainsKey(Id)) return;
            page.PortAddPage(Id, "Quiet Facility");
            var row = page.PortAddRow(Id, page.PortTogglePrefab);
            row.SetValues("Music only in danger", "Off", "On", () => power.Value ? 1 : 0);
            row.OnChange.AddListener(value => power.Value = value);
        }
    }

    // Shrieker audio also reports Gunshot and Friendly. Only register actual
    // firearm events, then compare with the sound the guard remembers.
    [HarmonyPatch(typeof(AIManager), "SoundEvent", new System.Type[] {
        typeof(PerceivableSoundProfile), typeof(Vector3), typeof(AIManager.Team) })]
    static class Shots
    {
        static readonly (Vector3 pos, float time)[] recent = new (Vector3, float)[128];
        static int cursor;

        static void Postfix(PerceivableSoundProfile __0, Vector3 __1, AIManager.Team __2)
        {
            if (__2 != AIManager.Team.Friendly || !__0 ||
                __0.RefId.RefId?.StartsWith("extref://footlong.base/PerceivableSoundProfile/Gunshot ", System.StringComparison.Ordinal) != true) return;
            recent[cursor] = (__1, Time.time);
            cursor = (cursor + 1) % recent.Length;
        }

        internal static bool Heard(SosigBrain.Memory memory)
        {
            var sound = memory.lastSound;
            if (sound.type != AIAudio.SoundType.Gunshot || sound.time <= 0f) return false;
            float heard = Time.time - memory.TimeSinceHeardSound;
            foreach (var shot in recent)
                if (shot.time > 0f && heard >= shot.time - .05f && heard <= shot.time + 2f &&
                    (shot.pos - sound.position).sqrMagnitude < .0025f) return true;
            return false;
        }
    }

    // The Hub uses the same music player. Its music only plays while a character
    // there would show a question mark, exclamation mark or fleeing icon.
    [HarmonyPatch(typeof(HubMusicController), "Start")]
    static class Hub
    {
        static readonly AccessTools.FieldRef<MusicController, EventInstance> Instance =
            AccessTools.FieldRefAccess<MusicController, EventInstance>("_musicInstance");
        static MusicController music;

        static void Postfix(MusicController ____musicController)
        {
            music = ____musicController;
            if (Plugin.On && music && Instance(music).isValid()) Instance(music).setVolume(0f);
        }

        internal static bool Owns(MusicController controller) => music && music == controller;

        // Same rules as the icon above a character. The game only refreshes the
        // icon in view, so read the state behind it instead.
        static bool Alerted(Sosig s, Player player)
        {
            var body = s.body;
            var brain = s.brain;
            if (!body || !brain || !brain.isActiveAndEnabled || body.Dead || body.Stunned ||
                body.Concussed || !body.FullyInControl) return false;
            var action = brain.CurrentBehavior;
            var status = action ? action.GetStatusSymbol() : SosigBody.StatusSymbol.None;
            if (status != SosigBody.StatusSymbol.None)
                return status == SosigBody.StatusSymbol.InCombat || status == SosigBody.StatusSymbol.Investigating ||
                    status == SosigBody.StatusSymbol.Suppressed || status == SosigBody.StatusSymbol.Fleeing;
            if (brain.IsInDangerOfAggro()) return true;
            var assessment = brain.neutralThreatAssessment;
            return assessment && player && assessment.Threshold < brain.memory.GetNeutralThreatLevel(player.AIEntity);
        }

        internal static bool AnyAlerted()
        {
            var ai = Singleton<AIManager>.I;
            if (!ai) return false;
            var player = Singleton<Player>.I;
            foreach (var s in ai.sosigs)
                if (s && s.isActiveAndEnabled && Alerted(s, player)) return true;
            return false;
        }
    }

    [HarmonyPatch(typeof(MusicController))]
    static class MusicPatch
    {
        static MusicController owner;
        static Score score;
        static float nextCheck;

        static bool IsEnemy(Sosig s)
        {
            var p = s.profile;
            if (!p || p.IsCivilian || s.team == AIManager.Team.Friendly ||
                (p.Role & (Role.Worker | Role.Merchant | Role.QuestGiver)) != 0 ||
                p.Family == Family.Hub || p.Family == Family.Office ||
                p.Family == Family.Science || p.Family == Family.Engineering) return false;
            return (p.Role & (Role.Guard | Role.AlertResponse | Role.Boss)) != 0 ||
                p.RefId.RefId == "extref://footlong.base/SosigProfile/SProfile_Containment_Ranger";
        }

        static void Observe(float now)
        {
            var player = Singleton<Player>.I;
            var ai = Singleton<AIManager>.I;
            int attackers = 0;
            bool suspicious = false;
            if (player && ai)
            {
                var position = player.Head ? player.Head.position : player.transform.position;
                var target = player.AIEntity;
                foreach (var s in ai.sosigs)
                {
                    if (!s || !s.isActiveAndEnabled || !IsEnemy(s) ||
                        !s.body || s.Dead || !s.brain || !s.brain.isActiveAndEnabled) continue;
                    var brain = s.brain;
                    var action = brain.CurrentBehavior;
                    if (!action) continue;
                    var threat = brain.MainThreat;
                    var status = action.GetStatusSymbol();
                    bool targeting = target != Unity.Entities.Entity.Null && threat.entity == target && !threat.neutralized;
                    if ((status == SosigBody.StatusSymbol.InCombat || status == SosigBody.StatusSymbol.Suppressed)
                        && targeting)
                    {
                        if (++attackers >= 4) break;
                    }
                    else if (!suspicious && (s.transform.position - position).sqrMagnitude <= 900f)
                    {
                        var name = action.GetType().Name;
                        bool listening = status == SosigBody.StatusSymbol.Investigating;
                        suspicious = Score.Investigating(targeting,
                            listening || name == "SosigBehaviorInvestigate" || name == "SosigBehaviorTriggerAlarm",
                            listening && Shots.Heard(brain.memory));
                    }
                }
            }
            score.Observe(now, SecuritySystem.AlertActive, attackers, suspicious);
        }

        [HarmonyPrefix, HarmonyPatch("Play")]
        static void BeforePlay(MusicController __instance, EventInstance ____musicInstance)
        {
            if (!Plugin.On) return;
            var facility = Singleton<Facility>.I;
            if (facility && facility.MusicController == __instance && ____musicInstance.isValid())
                ____musicInstance.setVolume(0f);
        }

        [HarmonyPrefix, HarmonyPatch("Update")]
        static void BeforeUpdate(MusicController __instance, EventInstance ____musicInstance,
            ref float ____globalIntensity, ref float ____globalSustainIntensity,
            List<MusicController.Envelope> ____envelopes)
        {
            if (!____musicInstance.isValid()) return;
            var facility = Singleton<Facility>.I;
            bool hub = Hub.Owns(__instance);
            if (!hub && (!facility || facility.MusicController != __instance)) return;
            if (!Plugin.On)
            {
                // Hand the music back to the game once, at full volume.
                if (owner == __instance) ____musicInstance.setVolume(1f);
                owner = null;
                score = null;
                return;
            }
            float now = Time.time;
            if (owner != __instance || (!hub && facility.State != Facility.GameState.Playing))
            {
                owner = __instance;
                score = null;
                ____musicInstance.setVolume(0f);
                return;
            }
            if (score == null) { score = new Score(); nextCheck = now; }
            if (now >= nextCheck)
            {
                if (hub) score.Observe(now, false, 0, Hub.AnyAlerted());
                else Observe(now);
                nextCheck = now + 0.2f;
            }
            score.Tick(now, Time.deltaTime);
            ____musicInstance.setVolume(score.Volume);
            if (hub) return; // Keep the Hub track's own intensity.
            // Keep the game's FMOD parameter and debug display in sync.
            ____envelopes.Clear();
            ____globalSustainIntensity = ____globalIntensity = score.Intensity;
        }
    }
}


