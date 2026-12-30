using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace StarterAssets.EditorTools
{
    [InitializeOnLoad]
    public static class SetupNetworkPrefabs
    {
        private const string NetworkFolder = "Assets/Resources/Network";
        private const string MatchStatePrefabPath = NetworkFolder + "/NetworkMatchState.prefab";
        private const string PlayerAvatarPrefabPath = NetworkFolder + "/NetworkPlayerAvatar.prefab";
        private const string BotAvatarPrefabPath = NetworkFolder + "/NetworkBotAvatar.prefab";

        static SetupNetworkPrefabs()
        {
            EditorApplication.delayCall += EnsureNetworkPrefabsExist;
        }

        [MenuItem("Kereke/Rebuild Network Prefabs")]
        public static void EnsureNetworkPrefabsExist()
        {
            bool hasMatch = AssetDatabase.LoadAssetAtPath<GameObject>(MatchStatePrefabPath) != null;
            bool hasAvatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerAvatarPrefabPath) != null;
            bool hasBot = AssetDatabase.LoadAssetAtPath<GameObject>(BotAvatarPrefabPath) != null;
            if (hasMatch && hasAvatar && hasBot) return;

            if (!Directory.Exists(NetworkFolder))
            {
                Directory.CreateDirectory(NetworkFolder);
            }

            if (!hasMatch)
            {
                var go = new GameObject("NetworkMatchState");
                go.AddComponent<NetworkObject>();
                go.AddComponent<NetworkMatchState>();
                PrefabUtility.SaveAsPrefabAsset(go, MatchStatePrefabPath);
                Object.DestroyImmediate(go);
            }

            if (!hasAvatar)
            {
                var go = new GameObject("NetworkPlayerAvatar");
                go.AddComponent<NetworkObject>();
                go.AddComponent<NetworkPlayerAvatar>();
                PrefabUtility.SaveAsPrefabAsset(go, PlayerAvatarPrefabPath);
                Object.DestroyImmediate(go);
            }

            if (!hasBot)
            {
                var go = new GameObject("NetworkBotAvatar");
                go.AddComponent<NetworkObject>();
                go.AddComponent<NetworkBotAvatar>();
                PrefabUtility.SaveAsPrefabAsset(go, BotAvatarPrefabPath);
                Object.DestroyImmediate(go);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Kereke] Prefabs de red generados en Assets/Resources/Network/");
        }
    }
}

// bot-sync-build
