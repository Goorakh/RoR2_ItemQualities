using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace ItemQualities
{
    public sealed class ReplaceShaders : MonoBehaviour
    {
#if UNITY_EDITOR
        private const string PREFIX = "Stubbed";
        private const int PREFIX_LENGTH = 7;

        private void Awake()
        {
            SwapShaders();
        }

        private void SwapShaders()
        {
            Renderer[] components = FindObjectsOfType<Renderer>(true);

            foreach (var renderer in components)
            {
                if (renderer.gameObject.scene != gameObject.scene)
                {
                    continue;
                }

                if (renderer.materials != null)
                {
                    var materials = renderer.materials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var material = materials[i];

                        if (!material)
                        {
                            continue;
                        }

                        swapShader(material);

                        materials[i] = material;
                    }

                    renderer.materials = materials;
                }
            }

            static void swapShader(Material material)
            {
                string stubbedShaderName = material.shader.name;
                if (!stubbedShaderName.StartsWith(PREFIX))
                {
                    return;
                }

                IList<IResourceLocation> resourceLocations = Addressables.LoadResourceLocationsAsync(stubbedShaderName.Substring(PREFIX_LENGTH) + ".shader", typeof(Shader)).WaitForCompletion();
                if (resourceLocations.Count > 0)
                {
                    material.shader = Addressables.LoadAssetAsync<Shader>(resourceLocations[0]).WaitForCompletion();
                }
            }
        }
#endif
    }
}
