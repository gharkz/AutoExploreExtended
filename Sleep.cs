using BepInEx.Configuration;
using HarmonyLib;
using Explorer = Elin_AutoExplore.Plugin;

namespace AutoExploreExtended
{
    // AutoExplore rests for low HP, MP or stamina only. Once you are Sleepy (when the game lets you sleep), this makes
    // it rest too; its own rest then sleeps, on your bed when you carry one.
    internal static class Sleep
    {
        private static ConfigEntry<bool> on;

        internal static void Bind(ConfigFile c)
        {
            on = c.Bind("Exploration", "SleepWhenSleepy", true,
                "When you become Sleepy, AutoExplore stops to sleep (on your bed if you carry one), as it rests for HP, MP and stamina.");
        }

        private static bool Sleepy => EClass.pc != null && !EClass.pc.isDead && EClass.pc.sleepiness.GetPhase() >= StatsSleepiness.Sleepy && EClass.pc.CanSleep();

        [HarmonyPatch(typeof(Explorer), "NeedsRest")]
        private static class RestWhenSleepy
        {
            private static void Postfix(ref bool __result) { if (!__result && on != null && on.Value && Sleepy) __result = true; }
        }
    }
}
