using UnityEngine;

namespace SephiriaAcheronMod
{
    public class Entry : WorkshopModBase
    {
        protected override void OnModLoaded()
        {
            Debug.Log("[AcheronMod] Hello World!");
        }

        protected override void OnModUnloaded()
        {
            Debug.Log("[AcheronMod] Mod unloaded.");
        }
    }
}