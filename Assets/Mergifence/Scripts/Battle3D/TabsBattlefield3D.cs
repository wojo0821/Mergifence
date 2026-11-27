using System.Collections.Generic;
using Mergifence.Data;
using UnityEngine;

namespace Mergifence.Battle3D
{
    /// <summary>
    /// 씬 뷰에서도 보이는 Prefab 3D 잔디 전장 컨트롤러:
    /// - 넓어진 블루 몹 설치 공간(반투명 오버레이 표시, 전투 시작 시 자동 숨김)
    /// - 셰이더 기반 땅 디테일 + 바람에 흩날리는 3D 잔디 + 외곽 듬성듬성한 나무(Prefab)
    /// - 마우스 휠 클릭(중클릭) 드래그 카메라 이동 & 스크롤 줌 + 노란 바닥 배치 링
    /// </summary>
    public class TabsBattlefield3D : MonoBehaviour
    {
        private class ActiveProjectile
        {
            public Transform Transform;
            public Vector3 Start;
            public Vector3 End;
            public float Progress;
            public float Duration;
        }

        private class ActiveSpark
        {
            public Transform Transform;
            public Vector3 Velocity;
            public float Life;
            public float MaxLife;
        }

        // 넓어진 플레이어 몹 설치 공간 (23.2m x 27.0m)
        public const float BlueMinX = -24.0f;
        public const float BlueMaxX = -0.8f;
        public const float FieldMinZ = -13.5f;
        public const float FieldMaxZ = 13.5f;

        [SerializeField] private GameObject mapPrefabInstance;
        [SerializeField] private GameObject placementZoneOverlay;

        public Camera ArenaCamera { get; private set; }

        public IReadOnlyList<TabsFighter3D> BlueFighters => _blueFighters;
        public IReadOnlyList<TabsFighter3D> RedFighters => _redFighters;
        public IReadOnlyList<TabsFighter3D> AllFighters => _allFighters;

        private readonly List<TabsFighter3D> _blueFighters = new List<TabsFighter3D>();
        private readonly List<TabsFighter3D> _redFighters = new List<TabsFighter3D>();
        private readonly List<TabsFighter3D> _allFighters = new List<TabsFighter3D>();
        private readonly List<ActiveProjectile> _projectiles = new List<ActiveProjectile>();
        private readonly List<ActiveSpark> _sparks = new List<ActiveSpark>();

        private Transform _unitsRoot;
        private Transform _placementCursorRing;

        private bool _isCombatActive;
        private float _cameraShake;

        // 자유 카메라 팬/줌 상태 (전장 전체가 시원하게 보이도록 Z축으로 뒤로 배치)
        private Vector3 _camFocus = new Vector3(0f, 0f, -1.0f);
        private Vector3 _targetFocus = new Vector3(0f, 0f, -1.0f);
        private float _camZoom = 1.0f;
        private float _targetZoom = 1.0f;

        private static readonly Vector3 BaseCameraOffset = new Vector3(0f, 23.5f, -33.5f);

        private void Awake()
        {
            EnsureCameraAndLights();
            EnsureMapAndUnitsRoot();
            BuildPlacementCursor();
        }

        private void EnsureCameraAndLights()
        {
            ArenaCamera = Camera.main ?? FindAnyObjectByType<Camera>();
            if (ArenaCamera == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                ArenaCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            ArenaCamera.orthographic = false;
            ArenaCamera.fieldOfView = 42f;
            ArenaCamera.nearClipPlane = 0.2f;
            ArenaCamera.farClipPlane = 280f;
            ArenaCamera.clearFlags = CameraClearFlags.SolidColor;
            ArenaCamera.backgroundColor = new Color(0.68f, 0.84f, 0.88f, 1f);
            ArenaCamera.transform.position = _camFocus + BaseCameraOffset * _camZoom;
            ArenaCamera.transform.LookAt(_camFocus);

            Light existingSun = FindAnyObjectByType<Light>();
            if (existingSun == null)
            {
                var lightGo = new GameObject("SunLight");
                var sun = lightGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1.0f, 0.97f, 0.90f);
                sun.intensity = 1.38f;
                sun.shadows = LightShadows.Soft;
                lightGo.transform.rotation = Quaternion.Euler(48f, -26f, 0f);
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.68f, 0.56f);
        }

        private void EnsureMapAndUnitsRoot()
        {
            if (_unitsRoot == null)
            {
                _unitsRoot = new GameObject("TabsUnitsRoot").transform;
                _unitsRoot.SetParent(transform, false);
            }

            // 씬에 이미 배치된 맵 Prefab 인스턴스 탐색
            if (mapPrefabInstance == null)
            {
                Transform existing = transform.Find("MergifenceGrassMap");
                if (existing != null) mapPrefabInstance = existing.gameObject;
            }

            if (mapPrefabInstance != null && placementZoneOverlay == null)
            {
                Transform zone = mapPrefabInstance.transform.Find("BluePlacementZone");
                if (zone != null) placementZoneOverlay = zone.gameObject;
            }

            // Prefab이 없는 씬에서 단독 실행될 경우에만 폴백 바닥 생성
            if (mapPrefabInstance == null)
            {
                BuildFallbackSimpleGround();
            }

            SetPlacementZoneVisible(true);
        }

        private void BuildFallbackSimpleGround()
        {
            mapPrefabInstance = new GameObject("FallbackGrassArena");
            mapPrefabInstance.transform.SetParent(transform, false);

            var groundGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            groundGo.name = "GrassField";
            groundGo.transform.SetParent(mapPrefabInstance.transform, false);
            groundGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            groundGo.transform.localScale = new Vector3(180f, 180f, 1f);
            Destroy(groundGo.GetComponent<Collider>());
            Shader groundShader = Shader.Find("Mergifence/GrassGroundDetail") ?? TabsCharacterBuilder.GetLitShader();
            groundGo.GetComponent<Renderer>().sharedMaterial = new Material(groundShader);

            float blueWidth = BlueMaxX - BlueMinX;
            float fieldDepth = FieldMaxZ - FieldMinZ;
            var zoneGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            zoneGo.name = "BluePlacementZone";
            zoneGo.transform.SetParent(mapPrefabInstance.transform, false);
            zoneGo.transform.localPosition = new Vector3((BlueMinX + BlueMaxX) * 0.5f, 0.04f, (FieldMinZ + FieldMaxZ) * 0.5f);
            zoneGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            zoneGo.transform.localScale = new Vector3(blueWidth, fieldDepth, 1f);
            Destroy(zoneGo.GetComponent<Collider>());
            Shader zoneShader = Shader.Find("Mergifence/PlacementZoneOverlay") ?? TabsCharacterBuilder.GetLitShader();
            zoneGo.GetComponent<Renderer>().sharedMaterial = new Material(zoneShader);
            placementZoneOverlay = zoneGo;
        }

        private void BuildPlacementCursor()
        {
            Mesh ringMesh = BuildFlatRingMesh(0.76f, 0.94f, 32);
            Material ringMat = TabsCharacterBuilder.CreateMaterial(new Color(0.96f, 0.86f, 0.34f), 0.1f, 0f, emissive: true, emissionBoost: 0.48f);
            var go = TabsCharacterBuilder.CreateMeshPart(ringMesh, transform, "BluePlacementRing",
                new Vector3(-6f, 0.06f, 0f), Vector3.one, ringMat, null, trackFlash: false);
            _placementCursorRing = go.transform;
            _placementCursorRing.gameObject.SetActive(false);
        }

        private void SetPlacementZoneVisible(bool visible)
        {
            if (placementZoneOverlay != null) placementZoneOverlay.SetActive(visible);
        }

        private static Mesh BuildFlatRingMesh(float innerRadius, float outerRadius, int segments)
        {
            var mesh = new Mesh { name = "PlacementRingMesh" };
            var verts = new Vector3[segments * 2];
            var tris = new int[segments * 6];
            var normals = new Vector3[segments * 2];

            for (int i = 0; i < segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);
                verts[i * 2] = new Vector3(ca * innerRadius, 0f, sa * innerRadius);
                verts[i * 2 + 1] = new Vector3(ca * outerRadius, 0f, sa * outerRadius);
                normals[i * 2] = Vector3.up;
                normals[i * 2 + 1] = Vector3.up;

                int next = (i + 1) % segments;
                int t = i * 6;
                tris[t] = i * 2;
                tris[t + 1] = next * 2 + 1;
                tris[t + 2] = i * 2 + 1;
                tris[t + 3] = i * 2;
                tris[t + 4] = next * 2;
                tris[t + 5] = next * 2 + 1;
            }

            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        // =====================================================================
        // MIDDLE-MOUSE CAMERA PAN & WHEEL ZOOM
        // =====================================================================

        public void PanCameraByScreenDelta(Vector2 panelDelta)
        {
            float panScale = 0.026f * _camZoom;
            _targetFocus.x = Mathf.Clamp(_targetFocus.x - panelDelta.x * panScale, -36f, 36f);
            _targetFocus.z = Mathf.Clamp(_targetFocus.z + panelDelta.y * panScale, -26f, 26f);
        }

        public void ZoomCamera(float wheelDeltaY)
        {
            _targetZoom = Mathf.Clamp(_targetZoom + wheelDeltaY * 0.07f, 0.35f, 2.15f);
        }

        public void ResetCamera()
        {
            _targetFocus = new Vector3(0f, 0f, -1.0f);
            _targetZoom = 1.0f;
        }

        // =====================================================================
        // MULTI-UNIT SYNC & RAYCAST PLACEMENT
        // =====================================================================

        public void SyncBluePlacedUnits(IReadOnlyList<PlacedUnitData> placedUnits)
        {
            ClearList(_blueFighters);
            if (placedUnits != null)
            {
                for (int i = 0; i < placedUnits.Count; i++)
                {
                    var p = placedUnits[i];
                    if (p?.Creature == null) continue;
                    var go = new GameObject($"BlueUnit_{i}_{p.Creature.Name}");
                    go.transform.SetParent(_unitsRoot, false);
                    var fighter = go.AddComponent<TabsFighter3D>();
                    fighter.Setup(p.Creature.Appearance, isPlayerTeam: true, p.WorldPosition, p.Creature.Name);
                    _blueFighters.Add(fighter);
                }
            }
            RebuildAllFightersList();
        }

        public void SyncRedCivilizationArmy(EnemyData enemy)
        {
            ClearList(_redFighters);
            if (enemy?.Units != null)
            {
                for (int i = 0; i < enemy.Units.Count; i++)
                {
                    var u = enemy.Units[i];
                    var go = new GameObject($"RedUnit_{i}_{u.UnitName}");
                    go.transform.SetParent(_unitsRoot, false);
                    var fighter = go.AddComponent<TabsFighter3D>();
                    fighter.Setup(u.Appearance, isPlayerTeam: false, u.FormationPosition, u.UnitName);
                    _redFighters.Add(fighter);
                }
            }
            RebuildAllFightersList();
        }

        private void ClearList(List<TabsFighter3D> list)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null) Destroy(list[i].gameObject);
            list.Clear();
        }

        private void RebuildAllFightersList()
        {
            _allFighters.Clear();
            _allFighters.AddRange(_blueFighters);
            _allFighters.AddRange(_redFighters);
        }

        public bool TryRaycastGroundFromPanel(Vector2 panelPos, Vector2 panelSize, out Vector3 worldPoint, out bool isInsideBlueZone)
        {
            worldPoint = Vector3.zero;
            isInsideBlueZone = false;
            if (ArenaCamera == null || panelSize.x <= 1f || panelSize.y <= 1f) return false;

            float normX = panelPos.x / panelSize.x;
            float normY = 1f - (panelPos.y / panelSize.y);
            Ray ray = ArenaCamera.ViewportPointToRay(new Vector3(normX, normY, 0f));

            Plane ground = new Plane(Vector3.up, Vector3.zero);
            if (!ground.Raycast(ray, out float enter)) return false;

            worldPoint = ray.GetPoint(enter);
            isInsideBlueZone = worldPoint.x >= BlueMinX && worldPoint.x <= BlueMaxX
                            && worldPoint.z >= FieldMinZ && worldPoint.z <= FieldMaxZ;
            return true;
        }

        public void UpdatePlacementCursor(bool visible, Vector3 worldPos)
        {
            if (_placementCursorRing == null) return;
            _placementCursorRing.gameObject.SetActive(visible && !_isCombatActive);
            if (visible) _placementCursorRing.position = new Vector3(worldPos.x, 0.06f, worldPos.z);
        }

        public int FindBlueUnitIndexNear(Vector3 worldPos, float maxRadius = 1.65f)
        {
            int bestIdx = -1;
            float bestDistSq = maxRadius * maxRadius;
            for (int i = 0; i < _blueFighters.Count; i++)
            {
                if (_blueFighters[i] == null) continue;
                Vector3 d = _blueFighters[i].transform.position - worldPos;
                d.y = 0f;
                if (d.sqrMagnitude < bestDistSq)
                {
                    bestDistSq = d.sqrMagnitude;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        public void StartCombatPresentation()
        {
            _isCombatActive = true;
            SetPlacementZoneVisible(false);
            UpdatePlacementCursor(false, Vector3.zero);
            ClearTransientEffects();
        }

        public void EndCombatPresentation(bool playerWon)
        {
            _isCombatActive = false;
            var winners = playerWon ? _blueFighters : _redFighters;
            for (int i = 0; i < winners.Count; i++)
            {
                if (winners[i] != null && !winners[i].IsDead) winners[i].TriggerVictory();
            }
        }

        public void ResetToPrepPresentation()
        {
            _isCombatActive = false;
            SetPlacementZoneVisible(true);
            ClearTransientEffects();
        }

        public void PlayAttackFx(TabsFighter3D attacker, TabsFighter3D defender, bool isHit, bool isCrit)
        {
            if (attacker == null || defender == null) return;
            attacker.TriggerAttackAnimation();

            if (attacker.Appearance.IsRanged)
            {
                Color projColor = attacker.Appearance.Weapon == WeaponPreset.Plasma
                    ? new Color(0.25f, 0.96f, 1f)
                    : attacker.Appearance.Weapon == WeaponPreset.Gun
                        ? new Color(1f, 0.84f, 0.28f)
                        : attacker.Appearance.GetAccentColor(new Color(0.92f, 0.45f, 1f));
                SpawnProjectile(attacker.WeaponTipWorldPos, defender.transform.position + Vector3.up * 1.25f, projColor);
            }

            if (isHit)
            {
                Vector3 knockDir = defender.transform.position - attacker.transform.position;
                defender.TriggerHitReaction(knockDir, isCrit);
                SpawnHitSparks(defender.transform.position + Vector3.up * 1.25f, isCrit ? new Color(1f, 0.84f, 0.25f) : Color.white, isCrit ? 9 : 4);
                if (isCrit) _cameraShake = 0.18f;
            }
            else
            {
                defender.TriggerDodgeMiss();
            }
        }

        public Vector2 WorldToPanelNormalized(Vector3 worldPos)
        {
            if (ArenaCamera == null) return new Vector2(0.5f, 0.35f);
            Vector3 vp = ArenaCamera.WorldToViewportPoint(worldPos);
            return new Vector2(Mathf.Clamp01(vp.x), Mathf.Clamp01(1f - vp.y));
        }

        private void SpawnProjectile(Vector3 start, Vector3 end, Color color)
        {
            var go = TabsCharacterBuilder.CreateMeshPart(TabsMeshLibrary.GetCrystalShard(), transform, "TabsProjectile",
                start, Vector3.one * 0.34f, TabsCharacterBuilder.CreateMaterial(color, 0.8f, 0f, emissive: true, emissionBoost: 2.2f), null, false);
            _projectiles.Add(new ActiveProjectile { Transform = go.transform, Start = start, End = end, Progress = 0f, Duration = 0.16f });
        }

        private void SpawnHitSparks(Vector3 center, Color color, int count)
        {
            Material mat = TabsCharacterBuilder.CreateMaterial(color, 0.7f, 0f, emissive: true, emissionBoost: 2.0f);
            Mesh shard = TabsMeshLibrary.GetCrystalShard();
            for (int i = 0; i < count; i++)
            {
                var go = TabsCharacterBuilder.CreateMeshPart(shard, transform, "HitSpark", center, Vector3.one * Random.Range(0.11f, 0.22f), mat, null, false);
                _sparks.Add(new ActiveSpark
                {
                    Transform = go.transform,
                    Velocity = new Vector3(Random.Range(-4.2f, 4.2f), Random.Range(2.0f, 5.8f), Random.Range(-3.2f, 3.2f)),
                    Life = 0f,
                    MaxLife = Random.Range(0.24f, 0.42f)
                });
            }
        }

        private void ClearTransientEffects()
        {
            for (int i = 0; i < _projectiles.Count; i++)
                if (_projectiles[i].Transform != null) Destroy(_projectiles[i].Transform.gameObject);
            _projectiles.Clear();

            for (int i = 0; i < _sparks.Count; i++)
                if (_sparks[i].Transform != null) Destroy(_sparks[i].Transform.gameObject);
            _sparks.Clear();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                p.Progress += dt / p.Duration;
                if (p.Progress >= 1f || p.Transform == null)
                {
                    if (p.Transform != null) Destroy(p.Transform.gameObject);
                    _projectiles.RemoveAt(i);
                    continue;
                }
                Vector3 pos = Vector3.Lerp(p.Start, p.End, p.Progress);
                pos.y += Mathf.Sin(p.Progress * Mathf.PI) * 0.45f;
                p.Transform.position = pos;
                p.Transform.Rotate(Vector3.forward, 540f * dt);
            }

            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                var s = _sparks[i];
                s.Life += dt;
                if (s.Life >= s.MaxLife || s.Transform == null)
                {
                    if (s.Transform != null) Destroy(s.Transform.gameObject);
                    _sparks.RemoveAt(i);
                    continue;
                }
                s.Velocity += Vector3.down * (14f * dt);
                s.Transform.position += s.Velocity * dt;
                s.Transform.Rotate(Vector3.one * (360f * dt));
                s.Transform.localScale = Vector3.one * (0.18f * (1f - s.Life / s.MaxLife));
            }

            UpdateFreeCamera(dt);
        }

        private void UpdateFreeCamera(float dt)
        {
            if (ArenaCamera == null) return;

            float smooth = Mathf.Clamp01(dt * 10f);
            _camFocus = Vector3.Lerp(_camFocus, _targetFocus, smooth);
            _camZoom = Mathf.Lerp(_camZoom, _targetZoom, smooth);

            Vector3 camPos = _camFocus + BaseCameraOffset * _camZoom;
            if (_cameraShake > 0f)
            {
                _cameraShake = Mathf.Max(0f, _cameraShake - dt);
                camPos += Random.insideUnitSphere * (_cameraShake * 0.7f);
            }

            ArenaCamera.transform.position = camPos;
            ArenaCamera.transform.LookAt(_camFocus);
        }
    }
}
