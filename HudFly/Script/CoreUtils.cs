using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Client
{
    public class CoreUtils
    {
        public static AssetService assetService = new AssetService();
    }

    public class AssetService
    {
        public void Destroy(GameObject listItemGo)
        {
            GameObject.Destroy(listItemGo);
        }

        public GameObject Instantiate(GameObject gameObject)
        {
            return GameObject.Instantiate(gameObject);
        }

        public void LoadAssetAsync<T>(string assetName, Action<Object> action) where T : Object
        {
            var load = Resources.Load<T>(assetName);
            action(load);
        }
    }
}