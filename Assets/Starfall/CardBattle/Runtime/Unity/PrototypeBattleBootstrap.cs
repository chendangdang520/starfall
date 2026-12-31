using UnityEngine;

namespace Starfall.CardBattle.Unity
{
    public static class PrototypeBattleBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsurePrototypeView()
        {
            if (Object.FindObjectOfType<PrototypeBattleView>() != null)
            {
                return;
            }

            GameObject host = new GameObject("Starfall Card Battle Prototype");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<PrototypeBattleView>();
        }
    }
}
