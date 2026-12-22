using BepInEx;
using Footlong;
using Footlong.AI;
using Footlong.Content;
using Role = Footlong.Content.SosigProfile.TagSosigRole;
using Family = Footlong.Content.SosigProfile.TagSosigFamily;
using UnityEngine;
using HarmonyLib;
using FMOD.Studio;
using System.Collections.Generic;

namespace QuietFacility
{
    [BepInPlugin("local.retubed.quietfacility", "Quiet Facility", "1.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        void Awake()
        {
            new Harmony("local.retubed.quietfacility").PatchAll(typeof(Plugin).Assembly);
            Logger.LogInfo("Facility music ready");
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
            var facility = Singleton<Facility>.I;
            if (facility && facility.MusicController == __instance && ____musicInstance.isValid())
                ____musicInstance.setVolume(0f);
        }

        [HarmonyPrefix, HarmonyPatch("Update")]
        static void BeforeUpdate(MusicController __instance, EventInstance ____musicInstance,
            ref float ____globalIntensity, ref float ____globalSustainIntensity,
            List<MusicController.Envelope> ____envelopes)
        {
            var facility = Singleton<Facility>.I;
            if (!facility || facility.MusicController != __instance || !____musicInstance.isValid()) return;
            float now = Time.time;
            if (owner != __instance || facility.State != Facility.GameState.Playing)
            {
                owner = __instance;
                score = null;
                ____musicInstance.setVolume(0f);
                return;
            }
            if (score == null) { score = new Score(); nextCheck = now; }
            if (now >= nextCheck)
            {
                Observe(now);
                nextCheck = now + 0.2f;
            }
            score.Tick(now, Time.deltaTime);
            // Keep the game's FMOD parameter and debug display in sync.
            ____envelopes.Clear();
            ____globalSustainIntensity = ____globalIntensity = score.Intensity;
            ____musicInstance.setVolume(score.Volume);
        }
    }
}


