using Toypocalypse.Game;
using UnityEngine;

namespace Toypocalypse.DevTools
{
    /// <summary>
    /// Finds the GameBootstrap among the objects kept across scene loads. DevTools hang off the composition
    /// root this way instead of through a static singleton.
    /// </summary>
    public static class DevToolsLocator
    {
        public static GameBootstrap FindBootstrap(GameObject persistentObject)
        {
            GameObject[] roots = persistentObject.scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].TryGetComponent(out GameBootstrap bootstrap) && bootstrap.isActiveAndEnabled)
                {
                    return bootstrap;
                }
            }

            return null;
        }
    }
}
