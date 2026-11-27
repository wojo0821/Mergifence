using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mergifence.Battle3D
{
    /// <summary>
    /// Blender에서 제작·내보낸 TABS 저폴리곤 모듈형 캐릭터 FBX(Assets/Resources/TabsModular/TabsCharacterKit.fbx)의
    /// 개별 메시를 이름으로 캐싱·제공합니다. FBX 임포트 전에도 TabsMeshLibrary 폴백으로 안전하게 동작합니다.
    /// </summary>
    public static class TabsBlenderMeshKit
    {
        private const string KitResourcePath = "TabsModular/TabsCharacterKit";
        private static Dictionary<string, Mesh> _meshes;
        private static bool _loaded;

        public static bool IsLoaded
        {
            get
            {
                EnsureLoaded();
                return _meshes != null && _meshes.Count > 0;
            }
        }

        public static int MeshCount
        {
            get
            {
                EnsureLoaded();
                return _meshes != null ? _meshes.Count : 0;
            }
        }

        public static void Reload()
        {
            _loaded = false;
            _meshes = null;
            EnsureLoaded();
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _meshes = new Dictionary<string, Mesh>(StringComparer.OrdinalIgnoreCase);

            Mesh[] all = Resources.LoadAll<Mesh>(KitResourcePath);
            if (all == null || all.Length == 0) return;

            for (int i = 0; i < all.Length; i++)
            {
                Mesh m = all[i];
                if (m == null || string.IsNullOrEmpty(m.name)) continue;
                _meshes[m.name] = m;
            }
        }

        public static Mesh Get(string meshName, Func<Mesh> fallback = null)
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(meshName) && _meshes != null)
            {
                if (_meshes.TryGetValue(meshName, out Mesh found) && found != null)
                    return found;

                // FBX 임포터가 이름 뒤에 _Mesh 또는 숫자 접미사를 붙이는 경우 대응
                foreach (var kv in _meshes)
                {
                    if (kv.Key.StartsWith(meshName, StringComparison.OrdinalIgnoreCase) && kv.Value != null)
                        return kv.Value;
                }
            }
            return fallback != null ? fallback() : TabsMeshLibrary.GetFacetedSphere(6, 5);
        }
    }
}
