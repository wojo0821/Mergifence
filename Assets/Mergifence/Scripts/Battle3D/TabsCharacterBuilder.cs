using System.Collections.Generic;
using Mergifence.Data;
using UnityEngine;

namespace Mergifence.Battle3D
{
    public class TabsFighterRig
    {
        public Transform Root;
        public Transform BodyPivot;
        public Transform Head;
        public Transform LeftArmPivot;
        public Transform RightArmPivot;
        public Transform LeftLegPivot;
        public Transform RightLegPivot;
        public Transform BackLeftLegPivot;
        public Transform BackRightLegPivot;
        public Transform WeaponTip;
        public Transform LeftWing;
        public Transform RightWing;
        public Transform AuraOrbitRoot;
        public float VisualHeight = 1.85f;
        public readonly List<MeshRenderer> FlashableRenderers = new List<MeshRenderer>();
        public readonly List<Material> FlashableMaterials = new List<Material>();
        public readonly List<Color> OriginalColors = new List<Color>();
        public bool IsFloating;
        public bool IsQuadruped;
        public bool IsDualWield;
    }

    /// <summary>
    /// Blender에서 제작한 TABS 저폴리곤 모듈형 FBX 키트(TabsBlenderMeshKit)를 조합해
    /// GPU 인스턴싱 + 공유 StylizedUnitLit 머티리얼 + 발밑 소프트 그림자로
    /// 수십~백여 기의 대규모 TABS 군단도 렉 없이 고화질로 렌더링하는 3D 캐릭터 빌더.
    /// </summary>
    public static class TabsCharacterBuilder
    {
        private static Shader _cachedLitShader;
        private static Material _cachedShadowMat;
        private static Mesh _cachedQuadMesh;
        private static readonly Dictionary<long, Material> _materialCache = new Dictionary<long, Material>();

        public static Shader GetLitShader()
        {
            if (_cachedLitShader == null)
            {
                _cachedLitShader = Shader.Find("Mergifence/StylizedUnitLit")
                    ?? Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Standard")
                    ?? Shader.Find("Sprites/Default");
            }
            return _cachedLitShader;
        }

        private static Material GetContactShadowMaterial()
        {
            if (_cachedShadowMat == null)
            {
                Shader sh = Shader.Find("Mergifence/SoftContactShadow");
                if (sh != null)
                {
                    _cachedShadowMat = new Material(sh) { enableInstancing = true };
                    _cachedShadowMat.SetColor("_ShadowColor", new Color(0.05f, 0.11f, 0.04f, 0.46f));
                }
            }
            return _cachedShadowMat;
        }

        private static Mesh GetUnitQuadMesh()
        {
            if (_cachedQuadMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _cachedQuadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(tmp);
            }
            return _cachedQuadMesh;
        }

        public static Material CreateMaterial(Color color, float smoothness = 0.25f, float metallic = 0.05f, bool emissive = false, float emissionBoost = 1.4f)
        {
            int r = Mathf.RoundToInt(Mathf.Clamp01(color.r) * 31f);
            int g = Mathf.RoundToInt(Mathf.Clamp01(color.g) * 31f);
            int b = Mathf.RoundToInt(Mathf.Clamp01(color.b) * 31f);
            int sm = Mathf.RoundToInt(Mathf.Clamp01(smoothness) * 7f);
            int mt = Mathf.RoundToInt(Mathf.Clamp01(metallic) * 7f);
            int em = emissive ? Mathf.Clamp(Mathf.RoundToInt(emissionBoost * 4f), 1, 15) : 0;
            long key = ((long)r) | ((long)g << 5) | ((long)b << 10) | ((long)sm << 15) | ((long)mt << 18) | ((long)em << 21);

            if (_materialCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            var mat = new Material(GetLitShader()) { enableInstancing = true };
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (emissive && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * emissionBoost);
            }

            _materialCache[key] = mat;
            return mat;
        }

        public static TabsFighterRig BuildCharacter(Transform parent, CreatureAppearance appearance, bool isPlayerTeam)
        {
            appearance = appearance.Sanitized();

            var rig = new TabsFighterRig
            {
                Root = new GameObject(isPlayerTeam ? "BlueFighterRig" : "RedFighterRig").transform,
                IsFloating = appearance.Body == BodyPreset.Float || appearance.Body == BodyPreset.Serpent,
                IsQuadruped = appearance.Body == BodyPreset.Beast,
                IsDualWield = appearance.Offhand == OffhandPreset.Dual
            };
            rig.Root.SetParent(parent, false);

            var bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(rig.Root, false);
            rig.BodyPivot = bodyPivot;

            // 부위별 색상 (커스텀 캐릭터는 AI 지정 색상을 선명하게 보존!)
            Color teamColor = isPlayerTeam ? new Color(0.22f, 0.54f, 0.96f) : new Color(0.92f, 0.26f, 0.28f);
            Color neutralSkin = new Color(0.76f, 0.72f, 0.68f);
            float tintStrength = appearance.CustomColors ? 1.0f : Mathf.Clamp01(0.45f + appearance.ApplyIntensity * 0.55f);

            Color skinColor = Color.Lerp(neutralSkin, appearance.GetSkinColor(teamColor), tintStrength);
            Color primaryColor = Color.Lerp(neutralSkin, appearance.GetPrimaryColor(teamColor), tintStrength);
            Color secondaryColor = appearance.GetSecondaryColor(new Color(0.22f, 0.28f, 0.38f));
            Color accentColor = appearance.GetAccentColor(new Color(0.96f, 0.80f, 0.30f));

            bool isMetallicBody = appearance.Body == BodyPreset.Mech || appearance.Outfit == OutfitPreset.Cyber || appearance.Outfit == OutfitPreset.Plate;
            Material skinMat = CreateMaterial(skinColor, smoothness: isMetallicBody ? 0.55f : 0.24f, metallic: isMetallicBody ? 0.55f : 0.04f);
            Material primaryMat = CreateMaterial(primaryColor, smoothness: isMetallicBody ? 0.58f : 0.28f, metallic: isMetallicBody ? 0.62f : 0.08f);
            Material secMat = CreateMaterial(secondaryColor, smoothness: 0.30f, metallic: isMetallicBody ? 0.45f : 0.12f);
            Material accentMat = CreateMaterial(accentColor, smoothness: 0.50f, metallic: 0.42f);
            Material goldMat = CreateMaterial(new Color(0.95f, 0.75f, 0.22f), smoothness: 0.62f, metallic: 0.75f);
            Material teamMat = CreateMaterial(teamColor, smoothness: 0.28f, metallic: 0.12f);
            Material metalMat = CreateMaterial(new Color(0.56f, 0.60f, 0.66f), smoothness: 0.68f, metallic: 0.80f);
            Material woodMat = CreateMaterial(new Color(0.48f, 0.31f, 0.17f), smoothness: 0.15f, metallic: 0f);
            Material glowMat = CreateMaterial(accentColor, smoothness: 0.85f, metallic: 0.1f, emissive: true, emissionBoost: 1.35f + appearance.ApplyIntensity * 0.9f);

            // 발밑 소프트 접지 그림자 (입체감 + 잔디 위 밀착감)
            Material shadowMat = GetContactShadowMaterial();
            if (shadowMat != null)
            {
                var shadowGo = CreateMeshPart(GetUnitQuadMesh(), rig.Root, "ContactShadow",
                    new Vector3(0f, 0.02f, 0f), new Vector3(1.55f, 1.55f, 1f), shadowMat, rig, trackFlash: false);
                shadowGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            // 발밑 팀 링 (아군/적군 구분)
            CreateMeshPart(TabsMeshLibrary.GetTaperedPrism(12, 0.56f, 0.56f, 0.04f), rig.Root, "TeamRing",
                new Vector3(0f, 0.03f, 0f), Vector3.one,
                CreateMaterial(teamColor, 0.2f, 0f, emissive: true, emissionBoost: 0.45f), rig, trackFlash: false);

            // 4족 맹수 / 뱀형은 전용 실루엣 처리, 인간형 계열(Human/Brute/Slim/Box/Mech/Titan/Float)은 Blender 모듈형 해부학 조립!
            if (appearance.Body == BodyPreset.Beast)
            {
                BuildBeastCharacter(bodyPivot, appearance, skinMat, primaryMat, secMat, accentMat, teamMat, metalMat, woodMat, glowMat, rig);
                rig.Root.localScale = Vector3.one * appearance.Scale;
                return rig;
            }
            if (appearance.Body == BodyPreset.Serpent)
            {
                BuildSerpentCharacter(bodyPivot, appearance, skinMat, primaryMat, secMat, accentMat, teamMat, metalMat, woodMat, glowMat, rig);
                rig.Root.localScale = Vector3.one * appearance.Scale;
                return rig;
            }

            // =====================================================================
            // 1. 체형별 기본 비율 + AI 부위별 세밀 스케일 합성
            // =====================================================================
            float baseTW = 1.0f, baseTH = 1.0f, baseTD = 1.0f;
            float baseArmT = 1.0f, baseArmL = 1.0f;
            float baseLegT = 1.0f, baseLegL = 1.0f;
            float baseHeadS = 1.0f;
            string torsoMeshName = "Body_Torso_Human";

            switch (appearance.Body)
            {
                case BodyPreset.Titan:
                    baseTW = 1.32f; baseTH = 1.18f; baseTD = 1.24f;
                    baseArmT = 1.34f; baseArmL = 1.12f; baseLegT = 1.30f; baseLegL = 1.08f; baseHeadS = 1.06f;
                    torsoMeshName = "Body_Torso_Muscular";
                    break;
                case BodyPreset.Brute:
                    baseTW = 1.24f; baseTH = 1.08f; baseTD = 1.18f;
                    baseArmT = 1.26f; baseArmL = 1.06f; baseLegT = 1.22f; baseLegL = 1.00f; baseHeadS = 1.02f;
                    torsoMeshName = "Body_Torso_Muscular";
                    break;
                case BodyPreset.Slim:
                    baseTW = 0.84f; baseTH = 1.02f; baseTD = 0.86f;
                    baseArmT = 0.80f; baseArmL = 1.04f; baseLegT = 0.82f; baseLegL = 1.08f; baseHeadS = 0.96f;
                    torsoMeshName = "Body_Torso_Slim";
                    break;
                case BodyPreset.Box:
                    baseTW = 1.05f; baseTH = 1.12f; baseTD = 0.95f;
                    baseArmT = 0.85f; baseArmL = 0.96f; baseLegT = 0.85f; baseLegL = 0.90f; baseHeadS = 1.00f;
                    torsoMeshName = "Body_Torso_Box";
                    break;
                case BodyPreset.Mech:
                    baseTW = 1.16f; baseTH = 1.06f; baseTD = 1.12f;
                    baseArmT = 1.12f; baseArmL = 1.04f; baseLegT = 1.15f; baseLegL = 1.04f; baseHeadS = 0.98f;
                    torsoMeshName = "Body_Torso_Box";
                    break;
                case BodyPreset.Float:
                    baseTW = 0.96f; baseTH = 1.04f; baseTD = 0.96f;
                    baseArmT = 0.88f; baseArmL = 1.00f; baseLegT = 0f; baseLegL = 0f; baseHeadS = 1.02f;
                    torsoMeshName = "Body_Torso_Float";
                    break;
            }

            float torsoW = Mathf.Clamp(baseTW * appearance.TorsoWidth, 0.50f, 2.20f);
            float torsoH = Mathf.Clamp(baseTH * appearance.TorsoHeight, 0.50f, 2.00f);
            float torsoD = Mathf.Clamp(baseTD * appearance.TorsoDepth, 0.50f, 1.95f);
            float armT = Mathf.Clamp(baseArmT * appearance.ArmThickness, 0.35f, 2.20f);
            float armL = Mathf.Clamp(baseArmL * appearance.ArmLength, 0.50f, 1.85f);
            float legT = Mathf.Clamp(baseLegT * appearance.LegThickness, 0.35f, 2.20f);
            float legL = appearance.Body == BodyPreset.Float ? 0f : Mathf.Clamp(baseLegL * appearance.LegLength, 0.45f, 1.85f);
            float headS = Mathf.Clamp(baseHeadS * appearance.HeadScale, 0.50f, 2.20f);

            // 해부학적 조인트 위치 계산 (발바닥이 항상 Y = 0에 정확히 닿도록!)
            float legHeightMeters = appearance.Body == BodyPreset.Float ? 0.65f : 0.78f * legL;
            float torsoCenterY = legHeightMeters + 0.34f * torsoH;
            float shoulderY = torsoCenterY + 0.25f * torsoH;
            float baseShoulderHalf = appearance.Body == BodyPreset.Box ? 0.30f : 0.255f;
            float shoulderX = baseShoulderHalf * torsoW + 0.03f * armT;
            float hipX = (appearance.Body == BodyPreset.Box ? 0.145f : 0.130f) * torsoW;
            float headY = torsoCenterY + 0.38f * torsoH + 0.16f * headS;

            // 2. 몸통 (TorsoRoot를 부모로 두어 의상/장신구/등장식이 몸통 크기와 완벽 연동!)
            var torsoRoot = new GameObject("TorsoRoot").transform;
            torsoRoot.SetParent(bodyPivot, false);
            torsoRoot.localPosition = new Vector3(0f, torsoCenterY, 0f);
            torsoRoot.localScale = new Vector3(torsoW, torsoH, torsoD);

            // 의상이 없거나 네모 일체형(스폰지밥 등)이면 몸통 베이스는 SkinColor, 의상이 있으면 PrimaryColor
            bool torsoUsesSkin = appearance.Head == HeadPreset.None || appearance.Outfit == OutfitPreset.None || appearance.Outfit == OutfitPreset.Suit;
            Material torsoBaseMat = torsoUsesSkin ? skinMat : primaryMat;

            Mesh torsoMesh = TabsBlenderMeshKit.Get(torsoMeshName, () => TabsMeshLibrary.GetTaperedPrism(6, 0.20f, 0.27f, 0.70f));
            CreateMeshPart(torsoMesh, torsoRoot, "TorsoMesh", Vector3.zero, Vector3.one, torsoBaseMat, rig);

            // 3. 머리 (7종 프리셋 + None 일체형 얼굴!)
            var headPivot = new GameObject("HeadPivot").transform;
            headPivot.SetParent(bodyPivot, false);
            if (appearance.Head == HeadPreset.None)
            {
                // 몸통 상단 전면이 곧 얼굴! (스폰지밥, 미니언, 블록 캐릭터 등)
                headPivot.localPosition = new Vector3(0f, torsoCenterY + 0.16f * torsoH, 0f);
                rig.Head = headPivot;
                BuildIntegratedTorsoEyes(torsoRoot, headS, rig);
                BuildDetailedHeadgear(headPivot, 0.42f * headS, appearance.Headgear, primaryMat, accentMat, metalMat, glowMat, rig, yLift: 0.16f * torsoH);
            }
            else
            {
                headPivot.localPosition = new Vector3(0f, headY, 0f);
                headPivot.localScale = Vector3.one * headS;
                rig.Head = headPivot;
                BuildSculptedHead(headPivot, appearance.Head, skinMat, primaryMat, secMat, accentMat, glowMat, rig);
                BuildDetailedHeadgear(headPivot, 1.0f, appearance.Headgear, primaryMat, accentMat, metalMat, glowMat, rig, yLift: 0f);
            }

            // 4. 다리
            if (appearance.Body == BodyPreset.Float)
            {
                CreateMeshPart(TabsMeshLibrary.GetCrystalShard(), bodyPivot, "FloatTail",
                    new Vector3(0f, 0.48f, 0f), new Vector3(0.45f * torsoW, -0.65f, 0.45f * torsoD), glowMat, rig, trackFlash: false);
            }
            else
            {
                Mesh legMesh = TabsBlenderMeshKit.Get("Body_Leg", () => TabsMeshLibrary.GetTaperedPrism(6, 0.08f, 0.10f, 0.78f));
                Material legMat = appearance.Outfit == OutfitPreset.None ? skinMat : secMat;
                if (appearance.Head == HeadPreset.None && appearance.Outfit == OutfitPreset.Suit) legMat = skinMat; // 반바지 + 맨다리 (스폰지밥!)
                rig.LeftLegPivot = BuildBlenderLimb(bodyPivot, "LeftLeg", new Vector3(-hipX, legHeightMeters, 0f),
                    new Vector3(legT, legL, legT), legMesh, legMat, rig);
                rig.RightLegPivot = BuildBlenderLimb(bodyPivot, "RightLeg", new Vector3(hipX, legHeightMeters, 0f),
                    new Vector3(legT, legL, legT), legMesh, legMat, rig);
            }

            // 5. 팔 (어깨 A-포즈로 자연스럽게 바깥쪽 배치)
            Mesh armMesh = TabsBlenderMeshKit.Get("Body_Arm", () => TabsMeshLibrary.GetTaperedPrism(6, 0.06f, 0.08f, 0.68f));
            bool armoredArms = appearance.Outfit == OutfitPreset.Cyber || appearance.Outfit == OutfitPreset.Plate || appearance.Outfit == OutfitPreset.Samurai;
            Material armMat = armoredArms ? primaryMat : skinMat;
            rig.LeftArmPivot = BuildBlenderLimb(bodyPivot, "LeftArm", new Vector3(-shoulderX, shoulderY, 0f),
                new Vector3(armT, armL, armT), armMesh, armMat, rig);
            rig.RightArmPivot = BuildBlenderLimb(bodyPivot, "RightArm", new Vector3(shoulderX, shoulderY, 0f),
                new Vector3(armT, armL, armT), armMesh, armMat, rig);

            float armLengthMeters = 0.66f * armL;

            // 6. 의상 / 갑옷 (9종: Blender 메시 기반, 몸통 스케일에 자동 밀착!)
            BuildDetailedOutfit(torsoRoot, appearance, primaryMat, secMat, accentMat, metalMat, glowMat, rig);

            // 7. 장신구 (8종: 건틀릿/넥타이/아크리액터/어깨갑주/벨트/안경/스카프!)
            BuildDetailedAccessory(torsoRoot, headPivot, rig.LeftArmPivot, rig.RightArmPivot, armLengthMeters, appearance,
                goldMat, accentMat, secMat, metalMat, glowMat, rig);

            // 8. 등 장식 (8종: 망토/천사날개/악마날개/가시/제트팩/깃발/등껍질)
            BuildDetailedBack(torsoRoot, appearance.Back, primaryMat, secMat, accentMat, metalMat, glowMat, rig);

            // 9. 주 무기 (14종) + 보조 장비 (6종: 방패/버클러/쌍수/보주/건틀릿)
            rig.WeaponTip = BuildDetailedWeapon(rig.RightArmPivot, armLengthMeters, appearance.Weapon, metalMat, woodMat, accentMat, glowMat, rig);
            BuildOffhand(rig.LeftArmPivot, armLengthMeters, appearance.Offhand, appearance.Weapon, appearance.Accessory,
                metalMat, woodMat, primaryMat, goldMat, accentMat, glowMat, rig);

            // 10. 원소 오라 (6종)
            var auraRoot = new GameObject("AuraOrbitRoot").transform;
            auraRoot.SetParent(bodyPivot, false);
            auraRoot.localPosition = new Vector3(0f, torsoCenterY + 0.10f, 0f);
            rig.AuraOrbitRoot = auraRoot;
            BuildElementalAura(auraRoot, appearance.Aura, appearance.ApplyIntensity, rig);

            rig.VisualHeight = (appearance.Head == HeadPreset.None ? torsoCenterY + 0.45f * torsoH : headY + 0.28f * headS) * appearance.Scale;
            rig.Root.localScale = Vector3.one * appearance.Scale;
            return rig;
        }

        private static Transform BuildBlenderLimb(Transform parent, string name, Vector3 pivotPos, Vector3 limbScale, Mesh mesh, Material mat, TabsFighterRig rig)
        {
            var pivot = new GameObject(name + "Pivot").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = pivotPos;
            CreateMeshPart(mesh, pivot, name + "Mesh", Vector3.zero, limbScale, mat, rig);
            return pivot;
        }

        private static void BuildIntegratedTorsoEyes(Transform torsoRoot, float headScale, TabsFighterRig rig)
        {
            Mesh eyeMesh = TabsBlenderMeshKit.Get("Part_Eye", () => TabsMeshLibrary.GetFacetedSphere(6, 5));
            Material whiteMat = CreateMaterial(Color.white, 0.5f, 0f);
            Material pupilMat = CreateMaterial(new Color(0.05f, 0.06f, 0.09f), 0.85f, 0f);

            float es = Mathf.Clamp(1.30f * headScale, 0.8f, 1.9f);
            for (int side = -1; side <= 1; side += 2)
            {
                float asym = side < 0 ? 1.05f : 0.94f;
                var eye = CreateMeshPart(eyeMesh, torsoRoot, side < 0 ? "EyeL" : "EyeR",
                    new Vector3(side * 0.10f, 0.16f, 0.19f), Vector3.one * (es * asym), whiteMat, rig, trackFlash: false);
                CreateMeshPart(eyeMesh, eye.transform, "Pupil",
                    new Vector3(side * 0.01f, side < 0 ? 0.006f : -0.005f, 0.042f), Vector3.one * 0.48f, pupilMat, rig, trackFlash: false);
            }
        }

        private static void BuildSculptedHead(
            Transform headPivot, HeadPreset head,
            Material skinMat, Material primaryMat, Material secMat, Material accentMat, Material glowMat, TabsFighterRig rig)
        {
            switch (head)
            {
                case HeadPreset.VisorHelm:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Head_VisorHelm", () => TabsMeshLibrary.GetTaperedPrism(8, 0.17f, 0.15f, 0.38f)),
                        headPivot, "VisorHelmBase", Vector3.zero, Vector3.one, primaryMat, rig);
                    CreateMeshPart(TabsBlenderMeshKit.Get("Part_Faceplate", () => TabsMeshLibrary.GetTaperedPrism(4, 0.12f, 0.12f, 0.24f)),
                        headPivot, "Faceplate", Vector3.zero, Vector3.one, secMat, rig);
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_CyberVisor", () => TabsMeshLibrary.GetTaperedPrism(4, 0.14f, 0.14f, 0.06f)),
                        headPivot, "VisorEyes", new Vector3(0f, 0.01f, 0.02f), new Vector3(0.75f, 0.65f, 0.80f), glowMat, rig, trackFlash: false);
                    return; // 바이저 헬멧은 발광 바이저 사용!
                case HeadPreset.Jaw:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Head_Jaw", () => TabsMeshLibrary.GetTaperedPrism(6, 0.15f, 0.17f, 0.40f)),
                        headPivot, "JawHead", Vector3.zero, Vector3.one, skinMat, rig);
                    break;
                case HeadPreset.Box:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Head_Box", () => TabsMeshLibrary.GetTaperedPrism(4, 0.22f, 0.22f, 0.38f)),
                        headPivot, "BoxHead", Vector3.zero, Vector3.one, skinMat, rig);
                    break;
                case HeadPreset.Snout:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Head_Snout", () => TabsMeshLibrary.GetFacetedSphere(7, 5)),
                        headPivot, "SnoutHead", Vector3.zero, Vector3.one, skinMat, rig);
                    break;
                case HeadPreset.Skull:
                    Material boneMat = CreateMaterial(new Color(0.93f, 0.91f, 0.85f), 0.25f, 0f);
                    CreateMeshPart(TabsBlenderMeshKit.Get("Head_Skull", () => TabsMeshLibrary.GetFacetedSphere(7, 5)),
                        headPivot, "SkullHead", Vector3.zero, Vector3.one, boneMat, rig);
                    break;
                case HeadPreset.Crystal:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Head_Crystal", () => TabsMeshLibrary.GetCrystalShard()),
                        headPivot, "CrystalHead", Vector3.zero, Vector3.one, glowMat, rig);
                    break;
                default:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Head_Round", () => TabsMeshLibrary.GetFacetedSphere(8, 6)),
                        headPivot, "RoundHead", Vector3.zero, Vector3.one, skinMat, rig);
                    break;
            }

            // TABS 시그니처 살짝 비대칭 동글눈!
            Mesh eyeMesh = TabsBlenderMeshKit.Get("Part_Eye", () => TabsMeshLibrary.GetFacetedSphere(6, 5));
            Material whiteMat = CreateMaterial(Color.white, 0.5f, 0f);
            Material pupilMat = CreateMaterial(new Color(0.05f, 0.06f, 0.09f), 0.85f, 0f);
            float eyeZ = head == HeadPreset.Box ? 0.165f : 0.148f;
            for (int side = -1; side <= 1; side += 2)
            {
                float asym = side < 0 ? 1.05f : 0.92f;
                var eye = CreateMeshPart(eyeMesh, headPivot, side < 0 ? "EyeL" : "EyeR",
                    new Vector3(side * 0.072f, 0.04f, eyeZ), Vector3.one * asym, whiteMat, rig, trackFlash: false);
                CreateMeshPart(eyeMesh, eye.transform, "Pupil",
                    new Vector3(side * 0.010f, side < 0 ? 0.007f : -0.006f, 0.042f), Vector3.one * 0.48f, pupilMat, rig, trackFlash: false);
            }
        }

        private static void BuildDetailedOutfit(
            Transform torsoRoot, CreatureAppearance appearance,
            Material primaryMat, Material secMat, Material accentMat, Material metalMat, Material glowMat, TabsFighterRig rig)
        {
            switch (appearance.Outfit)
            {
                case OutfitPreset.Fur:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Outfit_FurShawl"), torsoRoot, "FurShawl", Vector3.zero, Vector3.one, accentMat, rig);
                    CreateMeshPart(TabsBlenderMeshKit.Get("Outfit_TunicSkirt"), torsoRoot, "FurSkirt", Vector3.zero, Vector3.one, secMat, rig);
                    break;
                case OutfitPreset.Tunic:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Outfit_TunicSkirt"), torsoRoot, "TunicSkirt", Vector3.zero, Vector3.one, primaryMat, rig);
                    CreateMeshPart(TabsBlenderMeshKit.Get("Acc_Belt"), torsoRoot, "TunicBelt", Vector3.zero, Vector3.one, accentMat, rig);
                    break;
                case OutfitPreset.Suit:
                    // 일상/정장: 하의 반바지/바지(Secondary) + 상의 셔츠/칼라(Primary 또는 흰 셔츠)
                    Material shirtMat = (appearance.PrimaryColorHex == appearance.SkinColorHex)
                        ? CreateMaterial(new Color(0.96f, 0.96f, 0.98f), 0.35f, 0f)
                        : primaryMat;
                    CreateMeshPart(TabsBlenderMeshKit.Get("Outfit_Shorts"), torsoRoot, "SuitShorts", Vector3.zero, Vector3.one, secMat, rig);
                    CreateMeshPart(TabsBlenderMeshKit.Get("Outfit_ShirtBand"), torsoRoot, "SuitShirt", Vector3.zero, Vector3.one, shirtMat, rig);
                    break;
                case OutfitPreset.Robe:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Outfit_Robe"), torsoRoot, "RobeBody", Vector3.zero, Vector3.one, primaryMat, rig);
                    CreateMeshPart(TabsBlenderMeshKit.Get("Outfit_FurShawl"), torsoRoot, "RobeMantle", Vector3.zero, new Vector3(0.96f, 0.88f, 0.96f), accentMat, rig);
                    break;
                case OutfitPreset.Samurai:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Outfit_PlateChest"), torsoRoot, "SamuraiDo", Vector3.zero, Vector3.one, primaryMat, rig);
                    CreateMeshPart(TabsBlenderMeshKit.Get("Outfit_SamuraiPanels"), torsoRoot, "SamuraiPanels", Vector3.zero, Vector3.one, accentMat, rig);
                    break;
                case OutfitPreset.Plate:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Outfit_PlateChest"), torsoRoot, "PlateCuirass", Vector3.zero, Vector3.one, primaryMat, rig);
                    CreateMeshPart(TabsBlenderMeshKit.Get("Acc_Pauldrons"), torsoRoot, "PlatePauldrons", Vector3.zero, Vector3.one, accentMat, rig);
                    break;
                case OutfitPreset.Cyber:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Outfit_PlateChest"), torsoRoot, "CyberArmor", Vector3.zero, Vector3.one, primaryMat, rig);
                    CreateMeshPart(TabsBlenderMeshKit.Get("Acc_Pauldrons"), torsoRoot, "CyberShoulders", Vector3.zero, new Vector3(0.95f, 0.85f, 0.95f), secMat, rig);
                    if (appearance.Accessory != AccessoryPreset.ArcReactor)
                    {
                        CreateMeshPart(TabsBlenderMeshKit.Get("Acc_ArcReactor"), torsoRoot, "CyberCore", Vector3.zero, Vector3.one, glowMat, rig, trackFlash: false);
                    }
                    break;
                case OutfitPreset.Royal:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Outfit_PlateChest"), torsoRoot, "RoyalCuirass", Vector3.zero, Vector3.one, primaryMat, rig);
                    CreateMeshPart(TabsBlenderMeshKit.Get("Acc_Pauldrons"), torsoRoot, "RoyalPauldrons", Vector3.zero, Vector3.one, accentMat, rig);
                    CreateMeshPart(TabsBlenderMeshKit.Get("Acc_Belt"), torsoRoot, "RoyalBelt", Vector3.zero, Vector3.one, accentMat, rig);
                    break;
            }
        }

        private static void BuildDetailedAccessory(
            Transform torsoRoot, Transform headPivot, Transform leftArmPivot, Transform rightArmPivot, float armLen,
            CreatureAppearance appearance, Material goldMat, Material accentMat, Material secMat, Material metalMat, Material glowMat, TabsFighterRig rig)
        {
            switch (appearance.Accessory)
            {
                case AccessoryPreset.Gauntlet:
                    if (leftArmPivot != null)
                        AttachInfinityGauntlet(leftArmPivot, armLen, goldMat, rig);
                    break;
                case AccessoryPreset.Tie:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Acc_Tie"), torsoRoot, "Necktie", Vector3.zero, Vector3.one, accentMat, rig);
                    break;
                case AccessoryPreset.ArcReactor:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Acc_ArcReactor"), torsoRoot, "ArcReactor", Vector3.zero, Vector3.one, glowMat, rig, trackFlash: false);
                    break;
                case AccessoryPreset.Pauldrons:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Acc_Pauldrons"), torsoRoot, "AccPauldrons", Vector3.zero, Vector3.one * 1.04f, accentMat, rig);
                    break;
                case AccessoryPreset.Belt:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Acc_Belt"), torsoRoot, "AccBelt", Vector3.zero, Vector3.one * 1.03f, accentMat, rig);
                    break;
                case AccessoryPreset.Glasses:
                    if (headPivot != null)
                    {
                        Material darkGlass = CreateMaterial(new Color(0.08f, 0.10f, 0.14f), 0.9f, 0.4f);
                        CreateMeshPart(TabsBlenderMeshKit.Get("Acc_Glasses"), headPivot, "Glasses", Vector3.zero, Vector3.one, darkGlass, rig, trackFlash: false);
                    }
                    break;
                case AccessoryPreset.Scarf:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Acc_Scarf"), torsoRoot, "Scarf", Vector3.zero, Vector3.one, accentMat, rig);
                    break;
            }
        }

        private static void AttachInfinityGauntlet(Transform armPivot, float armLen, Material goldMat, TabsFighterRig rig)
        {
            var g = CreateMeshPart(TabsBlenderMeshKit.Get("Acc_Gauntlet", () => TabsMeshLibrary.GetTaperedPrism(6, 0.11f, 0.10f, 0.34f)),
                armPivot, "PowerGauntlet", new Vector3(0f, -armLen * 0.62f, 0f), Vector3.one * 1.12f, goldMat, rig);

            // 6색 발광 보석 스터드 (인피니티 건틀릿 포인트!)
            Color[] gemColors =
            {
                new Color(0.95f, 0.20f, 0.25f),
                new Color(0.25f, 0.55f, 1.00f),
                new Color(0.75f, 0.28f, 1.00f),
                new Color(1.00f, 0.58f, 0.15f),
                new Color(0.22f, 0.95f, 0.42f),
                new Color(1.00f, 0.90f, 0.24f)
            };
            Vector3[] gemOffsets =
            {
                new Vector3(-0.055f, -0.22f, 0.11f),
                new Vector3(-0.018f, -0.225f, 0.115f),
                new Vector3( 0.018f, -0.225f, 0.115f),
                new Vector3( 0.055f, -0.22f, 0.11f),
                new Vector3( 0.080f, -0.18f, 0.04f),
                new Vector3( 0.000f, -0.14f, 0.115f)
            };
            Mesh gemMesh = TabsBlenderMeshKit.Get("Part_Eye", () => TabsMeshLibrary.GetFacetedSphere(5, 4));
            for (int i = 0; i < gemColors.Length; i++)
            {
                Material gm = CreateMaterial(gemColors[i], 0.9f, 0.1f, emissive: true, emissionBoost: 2.2f);
                CreateMeshPart(gemMesh, g.transform, "Gem_" + i, gemOffsets[i], Vector3.one * 0.42f, gm, rig, trackFlash: false);
            }
        }

        private static void BuildDetailedHeadgear(
            Transform headPivot, float scaleFactor, HeadgearPreset gear,
            Material primaryMat, Material accentMat, Material metalMat, Material glowMat, TabsFighterRig rig, float yLift)
        {
            if (gear == HeadgearPreset.None) return;
            Vector3 pos = new Vector3(0f, yLift, 0f);
            Vector3 sc = Vector3.one * scaleFactor;

            switch (gear)
            {
                case HeadgearPreset.Horns:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_Horns"), headPivot, "Horns", pos, sc, accentMat, rig);
                    break;
                case HeadgearPreset.Antlers:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_Horns"), headPivot, "Antlers", pos, sc * 1.35f, accentMat, rig);
                    break;
                case HeadgearPreset.Crown:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_Crown"), headPivot, "Crown", pos, sc, accentMat, rig);
                    break;
                case HeadgearPreset.KnightHelm:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_KnightHelm"), headPivot, "KnightHelm", pos, sc, metalMat, rig);
                    break;
                case HeadgearPreset.SamuraiHelm:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_SamuraiHelm"), headPivot, "SamuraiHelm", pos, sc, metalMat, rig);
                    break;
                case HeadgearPreset.RomanCrest:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_RomanCrest"), headPivot, "RomanCrest", pos, sc, accentMat, rig);
                    break;
                case HeadgearPreset.Bicorne:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_Bicorne"), headPivot, "Bicorne", pos, sc, metalMat, rig);
                    break;
                case HeadgearPreset.Halo:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_Halo"), headPivot, "Halo", pos, sc, glowMat, rig, trackFlash: false);
                    break;
                case HeadgearPreset.CyberVisor:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_CyberVisor"), headPivot, "CyberVisor", pos, sc, glowMat, rig, trackFlash: false);
                    break;
                case HeadgearPreset.Cap:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_Cap"), headPivot, "Cap", pos, sc, primaryMat, rig);
                    break;
                case HeadgearPreset.WizardHat:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_WizardHat"), headPivot, "WizardHat", pos, sc, primaryMat, rig);
                    break;
                case HeadgearPreset.SpikyHair:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Gear_SpikyHair"), headPivot, "SpikyHair", pos, sc, accentMat, rig);
                    break;
            }
        }

        private static void BuildDetailedBack(
            Transform torsoRoot, BackPreset back,
            Material primaryMat, Material secMat, Material accentMat, Material metalMat, Material glowMat, TabsFighterRig rig)
        {
            switch (back)
            {
                case BackPreset.Cape:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Back_Cape"), torsoRoot, "FlowCape", Vector3.zero, Vector3.one, accentMat, rig);
                    break;
                case BackPreset.WingsAngel:
                case BackPreset.WingsDemon:
                    bool demon = back == BackPreset.WingsDemon;
                    Material wMat = demon ? secMat : glowMat;
                    Mesh wMesh = TabsBlenderMeshKit.Get(demon ? "Back_WingDemon" : "Back_WingAngel", () => TabsMeshLibrary.GetWingMesh(demon));

                    var lw = new GameObject("LeftWing").transform;
                    lw.SetParent(torsoRoot, false);
                    lw.localPosition = new Vector3(-0.14f, 0.14f, -0.15f);
                    CreateMeshPart(wMesh, lw, "WingMeshL", Vector3.zero, new Vector3(-1f, 1f, 1f), wMat, rig, trackFlash: !demon);
                    rig.LeftWing = lw;

                    var rw = new GameObject("RightWing").transform;
                    rw.SetParent(torsoRoot, false);
                    rw.localPosition = new Vector3(0.14f, 0.14f, -0.15f);
                    CreateMeshPart(wMesh, rw, "WingMeshR", Vector3.zero, Vector3.one, wMat, rig, trackFlash: !demon);
                    rig.RightWing = rw;
                    break;
                case BackPreset.Spikes:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Back_Spikes"), torsoRoot, "DorsalSpikes", Vector3.zero, Vector3.one, accentMat, rig);
                    break;
                case BackPreset.Jetpack:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Back_Jetpack"), torsoRoot, "Jetpack", Vector3.zero, Vector3.one, metalMat, rig);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        CreateMeshPart(TabsMeshLibrary.GetCrystalShard(), torsoRoot, "JetFlame" + s,
                            new Vector3(s * 0.12f, -0.26f, -0.22f), new Vector3(0.14f, -0.28f, 0.14f), glowMat, rig, trackFlash: false);
                    }
                    break;
                case BackPreset.Banners:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Back_Banners"), torsoRoot, "SashimonoBanners", Vector3.zero, Vector3.one, primaryMat, rig);
                    break;
                case BackPreset.Shell:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Back_Shell"), torsoRoot, "BackShell", Vector3.zero, Vector3.one, secMat, rig);
                    break;
            }
        }

        private static Transform BuildDetailedWeapon(
            Transform armPivot, float armLen, WeaponPreset weapon,
            Material metalMat, Material woodMat, Material accentMat, Material glowMat, TabsFighterRig rig)
        {
            var mount = new GameObject("WeaponMount").transform;
            mount.SetParent(armPivot, false);
            mount.localPosition = new Vector3(0f, -armLen * 0.92f, 0.04f);

            var tip = new GameObject("WeaponTip").transform;
            tip.SetParent(mount, false);
            tip.localPosition = new Vector3(0f, 0f, 1.05f);

            switch (weapon)
            {
                case WeaponPreset.Club:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Wep_Club"), mount, "Club", Vector3.zero, Vector3.one, woodMat, rig);
                    tip.localPosition = new Vector3(0f, 0f, 0.95f);
                    break;
                case WeaponPreset.Sword:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Wep_Sword"), mount, "Sword", Vector3.zero, Vector3.one, metalMat, rig);
                    tip.localPosition = new Vector3(0f, 0f, 1.15f);
                    break;
                case WeaponPreset.Greatsword:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Wep_Sword"), mount, "Greatsword", Vector3.zero, new Vector3(1.35f, 1.35f, 1.40f), metalMat, rig);
                    tip.localPosition = new Vector3(0f, 0f, 1.55f);
                    break;
                case WeaponPreset.DoubleBlade:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Wep_DoubleBlade"), mount, "DoubleBlade", Vector3.zero, Vector3.one * 1.15f, metalMat, rig);
                    tip.localPosition = new Vector3(0f, 0f, 1.35f);
                    break;
                case WeaponPreset.Katana:
                    CreateMeshPart(TabsMeshLibrary.GetSculptedBlade(curvedKatana: true), mount, "KatanaBlade", new Vector3(0f, 0f, 0.10f), Vector3.one * 0.85f, metalMat, rig);
                    tip.localPosition = new Vector3(0f, 0.16f, 1.35f);
                    break;
                case WeaponPreset.Axe:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Wep_Axe"), mount, "Axe", Vector3.zero, Vector3.one, metalMat, rig);
                    tip.localPosition = new Vector3(0f, 0f, 1.05f);
                    break;
                case WeaponPreset.Hammer:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Wep_Hammer"), mount, "Hammer", Vector3.zero, Vector3.one, metalMat, rig);
                    tip.localPosition = new Vector3(0f, 0f, 1.05f);
                    break;
                case WeaponPreset.Spear:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Wep_Spear"), mount, "Spear", Vector3.zero, Vector3.one, woodMat, rig);
                    tip.localPosition = new Vector3(0f, 0f, 1.75f);
                    break;
                case WeaponPreset.Staff:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Wep_Staff"), mount, "Staff", Vector3.zero, Vector3.one, woodMat, rig);
                    CreateMeshPart(TabsMeshLibrary.GetCrystalShard(), mount, "StaffGem", new Vector3(0f, 0f, 1.28f), Vector3.one * 0.28f, glowMat, rig, trackFlash: false);
                    tip.localPosition = new Vector3(0f, 0f, 1.40f);
                    break;
                case WeaponPreset.Bow:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Wep_Bow"), mount, "Bow", Vector3.zero, Vector3.one, woodMat, rig);
                    tip.localPosition = new Vector3(0f, 0f, 0.55f);
                    break;
                case WeaponPreset.Gun:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Wep_Gun"), mount, "Gun", Vector3.zero, Vector3.one, metalMat, rig);
                    tip.localPosition = new Vector3(0f, 0.06f, 1.05f);
                    break;
                case WeaponPreset.Plasma:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Wep_Plasma"), mount, "PlasmaRepulsor", Vector3.zero, Vector3.one, metalMat, rig);
                    CreateMeshPart(TabsMeshLibrary.GetFacetedSphere(6, 5), mount, "PlasmaMuzzle", new Vector3(0f, 0f, 0.42f), Vector3.one * 0.14f, glowMat, rig, trackFlash: false);
                    tip.localPosition = new Vector3(0f, 0f, 0.50f);
                    break;
                case WeaponPreset.Spatula:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Wep_Spatula"), mount, "Spatula", Vector3.zero, Vector3.one, metalMat, rig);
                    tip.localPosition = new Vector3(0f, 0f, 0.78f);
                    break;
                default: // Fists
                    tip.localPosition = new Vector3(0f, 0f, 0.25f);
                    break;
            }
            return tip;
        }

        private static void BuildOffhand(
            Transform leftArmPivot, float armLen, OffhandPreset offhand, WeaponPreset mainWeapon, AccessoryPreset accessory,
            Material metalMat, Material woodMat, Material primaryMat, Material goldMat, Material accentMat, Material glowMat, TabsFighterRig rig)
        {
            if (offhand == OffhandPreset.None) return;
            if (offhand == OffhandPreset.Gauntlet)
            {
                // Accessory로 이미 장착했으면 중복 생성 방지
                if (accessory != AccessoryPreset.Gauntlet && leftArmPivot != null)
                    AttachInfinityGauntlet(leftArmPivot, armLen, goldMat, rig);
                return;
            }

            var mount = new GameObject("OffhandMount").transform;
            mount.SetParent(leftArmPivot, false);
            mount.localPosition = new Vector3(0f, -armLen * 0.85f, 0.08f);

            switch (offhand)
            {
                case OffhandPreset.Shield:
                    CreateMeshPart(TabsBlenderMeshKit.Get("Off_Shield", () => TabsMeshLibrary.GetKiteShield()), mount, "KiteShield",
                        new Vector3(-0.10f, 0.04f, 0.10f), Vector3.one * 1.05f, primaryMat, rig);
                    break;
                case OffhandPreset.Buckler:
                    CreateMeshPart(TabsMeshLibrary.GetTaperedPrism(8, 0.26f, 0.22f, 0.07f), mount, "Buckler",
                        new Vector3(-0.10f, 0f, 0.10f), Vector3.one, accentMat, rig).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                case OffhandPreset.Orb:
                    CreateMeshPart(TabsMeshLibrary.GetCrystalShard(), mount, "OffhandOrb",
                        new Vector3(0f, 0.10f, 0.24f), Vector3.one * 0.34f, glowMat, rig, trackFlash: false);
                    break;
                case OffhandPreset.Dual:
                    WeaponPreset dualWep = mainWeapon == WeaponPreset.Fists ? WeaponPreset.Sword : mainWeapon;
                    BuildDetailedWeapon(leftArmPivot, armLen, dualWep, metalMat, woodMat, accentMat, glowMat, rig);
                    break;
            }
        }

        private static void BuildBeastCharacter(
            Transform bodyPivot, CreatureAppearance appearance,
            Material skinMat, Material primaryMat, Material secMat, Material accentMat, Material teamMat, Material metalMat, Material woodMat, Material glowMat, TabsFighterRig rig)
        {
            float legL = 0.72f * appearance.LegLength;
            float torsoW = appearance.TorsoWidth;
            float torsoH = appearance.TorsoHeight;
            float torsoD = appearance.TorsoDepth;

            CreateMeshPart(TabsMeshLibrary.GetFacetedSphere(8, 6), bodyPivot, "BeastTorso",
                new Vector3(0f, legL + 0.24f * torsoH, 0f), new Vector3(0.75f * torsoW, 0.62f * torsoH, 1.30f * torsoD), skinMat, rig);

            var headPivot = new GameObject("HeadPivot").transform;
            headPivot.SetParent(bodyPivot, false);
            headPivot.localPosition = new Vector3(0f, legL + 0.56f * torsoH, 0.76f * torsoD);
            headPivot.localScale = Vector3.one * appearance.HeadScale;
            rig.Head = headPivot;
            BuildSculptedHead(headPivot, appearance.Head == HeadPreset.Round ? HeadPreset.Snout : appearance.Head, skinMat, primaryMat, secMat, accentMat, glowMat, rig);
            BuildDetailedHeadgear(headPivot, 1.0f, appearance.Headgear, primaryMat, accentMat, metalMat, glowMat, rig, 0f);

            Mesh legMesh = TabsBlenderMeshKit.Get("Body_Leg");
            Vector3 ls = new Vector3(appearance.LegThickness * 0.9f, appearance.LegLength * 0.9f, appearance.LegThickness * 0.9f);
            rig.LeftLegPivot = BuildBlenderLimb(bodyPivot, "LegFL", new Vector3(-0.32f * torsoW, legL, 0.42f * torsoD), ls, legMesh, secMat, rig);
            rig.RightLegPivot = BuildBlenderLimb(bodyPivot, "LegFR", new Vector3(0.32f * torsoW, legL, 0.42f * torsoD), ls, legMesh, secMat, rig);
            rig.BackLeftLegPivot = BuildBlenderLimb(bodyPivot, "LegBL", new Vector3(-0.32f * torsoW, legL, -0.42f * torsoD), ls, legMesh, secMat, rig);
            rig.BackRightLegPivot = BuildBlenderLimb(bodyPivot, "LegBR", new Vector3(0.32f * torsoW, legL, -0.42f * torsoD), ls, legMesh, secMat, rig);

            var tail = CreateMeshPart(TabsMeshLibrary.GetCurvedHorn(), bodyPivot, "BeastTail",
                new Vector3(0f, legL + 0.26f * torsoH, -0.66f * torsoD), new Vector3(0.8f, 1.0f, -1.0f), accentMat, rig);
            tail.transform.localRotation = Quaternion.Euler(-38f, 0f, 0f);

            rig.LeftArmPivot = new GameObject("LeftArmPivot").transform;
            rig.LeftArmPivot.SetParent(bodyPivot, false);
            rig.LeftArmPivot.localPosition = new Vector3(-0.40f, legL + 0.3f, 0.42f);
            rig.RightArmPivot = new GameObject("RightArmPivot").transform;
            rig.RightArmPivot.SetParent(bodyPivot, false);
            rig.RightArmPivot.localPosition = new Vector3(0.40f, legL + 0.3f, 0.42f);
            rig.WeaponTip = BuildDetailedWeapon(rig.RightArmPivot, 0.45f, appearance.Weapon, metalMat, woodMat, accentMat, glowMat, rig);

            var auraRoot = new GameObject("AuraOrbitRoot").transform;
            auraRoot.SetParent(bodyPivot, false);
            auraRoot.localPosition = new Vector3(0f, legL + 0.35f, 0f);
            rig.AuraOrbitRoot = auraRoot;
            BuildElementalAura(auraRoot, appearance.Aura, appearance.ApplyIntensity, rig);
            rig.VisualHeight = (legL + 0.90f * torsoH) * appearance.Scale;
        }

        private static void BuildSerpentCharacter(
            Transform bodyPivot, CreatureAppearance appearance,
            Material skinMat, Material primaryMat, Material secMat, Material accentMat, Material teamMat, Material metalMat, Material woodMat, Material glowMat, TabsFighterRig rig)
        {
            var torsoRoot = new GameObject("TorsoRoot").transform;
            torsoRoot.SetParent(bodyPivot, false);
            torsoRoot.localPosition = new Vector3(0f, 1.15f, 0f);
            torsoRoot.localScale = new Vector3(appearance.TorsoWidth, appearance.TorsoHeight, appearance.TorsoDepth);
            CreateMeshPart(TabsBlenderMeshKit.Get("Body_Torso_Slim"), torsoRoot, "SerpentTorso", Vector3.zero, Vector3.one, skinMat, rig);

            for (int seg = 0; seg < 4; seg++)
            {
                float s = Mathf.Lerp(0.46f, 0.20f, seg / 3f);
                CreateMeshPart(TabsMeshLibrary.GetFacetedSphere(6, 5), bodyPivot, "SerpentSeg_" + seg,
                    new Vector3(0f, 0.65f - seg * 0.13f, -0.22f - seg * 0.32f),
                    new Vector3(s, s * 0.85f, s * 1.25f), seg % 2 == 0 ? skinMat : accentMat, rig);
            }

            var headPivot = new GameObject("HeadPivot").transform;
            headPivot.SetParent(bodyPivot, false);
            headPivot.localPosition = new Vector3(0f, 1.15f + 0.54f * appearance.TorsoHeight, 0.12f);
            headPivot.localScale = Vector3.one * appearance.HeadScale;
            rig.Head = headPivot;
            BuildSculptedHead(headPivot, appearance.Head, skinMat, primaryMat, secMat, accentMat, glowMat, rig);
            BuildDetailedHeadgear(headPivot, 1.0f, appearance.Headgear, primaryMat, accentMat, metalMat, glowMat, rig, 0f);

            Mesh armMesh = TabsBlenderMeshKit.Get("Body_Arm");
            Vector3 ascl = new Vector3(appearance.ArmThickness, appearance.ArmLength, appearance.ArmThickness);
            rig.LeftArmPivot = BuildBlenderLimb(bodyPivot, "LeftArm", new Vector3(-0.28f * appearance.TorsoWidth, 1.38f, 0f), ascl, armMesh, skinMat, rig);
            rig.RightArmPivot = BuildBlenderLimb(bodyPivot, "RightArm", new Vector3(0.28f * appearance.TorsoWidth, 1.38f, 0f), ascl, armMesh, skinMat, rig);
            rig.WeaponTip = BuildDetailedWeapon(rig.RightArmPivot, 0.66f * appearance.ArmLength, appearance.Weapon, metalMat, woodMat, accentMat, glowMat, rig);

            BuildDetailedBack(torsoRoot, appearance.Back, primaryMat, secMat, accentMat, metalMat, glowMat, rig);
            var auraRoot = new GameObject("AuraOrbitRoot").transform;
            auraRoot.SetParent(bodyPivot, false);
            auraRoot.localPosition = new Vector3(0f, 1.25f, 0f);
            rig.AuraOrbitRoot = auraRoot;
            BuildElementalAura(auraRoot, appearance.Aura, appearance.ApplyIntensity, rig);
            rig.VisualHeight = 1.95f * appearance.Scale;
        }

        private static void BuildElementalAura(Transform auraRoot, AuraPreset aura, float applyIntensity, TabsFighterRig rig)
        {
            if (aura == AuraPreset.None || applyIntensity < 0.25f) return;

            Color auraColor = aura switch
            {
                AuraPreset.Fire => new Color(1.0f, 0.42f, 0.12f),
                AuraPreset.Ice => new Color(0.38f, 0.88f, 1.0f),
                AuraPreset.Lightning => new Color(1.0f, 0.90f, 0.25f),
                AuraPreset.Void => new Color(0.68f, 0.28f, 1.0f),
                AuraPreset.Holy => new Color(1.0f, 0.95f, 0.58f),
                _ => Color.white
            };

            int count = Mathf.Clamp(Mathf.RoundToInt(2 + applyIntensity * 4f), 2, 6);
            float shardScale = Mathf.Lerp(0.16f, 0.30f, Mathf.Clamp01(applyIntensity));
            Material mat = CreateMaterial(auraColor, 0.85f, 0.1f, emissive: true, emissionBoost: 1.5f + applyIntensity * 1.2f);

            for (int i = 0; i < count; i++)
            {
                float ang = (360f * i / count) * Mathf.Deg2Rad;
                CreateMeshPart(TabsMeshLibrary.GetCrystalShard(), auraRoot, "AuraShard_" + i,
                    new Vector3(Mathf.Cos(ang) * 0.92f, Mathf.Sin(ang * 2f) * 0.22f + 0.12f, Mathf.Sin(ang) * 0.92f),
                    Vector3.one * shardScale, mat, rig, trackFlash: false);
            }
        }

        public static GameObject CreateMeshPart(
            Mesh mesh, Transform parent, string name, Vector3 localPos, Vector3 localScale,
            Material mat, TabsFighterRig rig, bool trackFlash = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            if (rig != null && trackFlash)
            {
                rig.FlashableRenderers.Add(mr);
            }
            return go;
        }
    }
}
