using Mergifence.Data;
using UnityEngine;

namespace Mergifence.Battle3D
{
    /// <summary>
    /// DOTS Burst/Job 이동 엔진과 연동되는 초경량 3D TABS 전사 비주얼 컨트롤러.
    /// - 이동/타겟팅/군집 분리는 DotsArmyStepJob + DotsApplyTransformsJob에서 멀티코어 Burst로 처리
    /// - 피격 플래시는 공유 머티리얼을 복제하지 않는 MaterialPropertyBlock으로 GPU 인스턴싱 100% 유지!
    /// </summary>
    public class TabsFighter3D : MonoBehaviour
    {
        private static readonly int FlashColorPropId = Shader.PropertyToID("_FlashColor");
        private static MaterialPropertyBlock _sharedPropBlock;
        private static Camera _cachedMainCamera;

        public bool IsPlayerTeam { get; private set; }
        public string UnitLabel { get; private set; }
        public CreatureAppearance Appearance { get; private set; }
        public TabsFighterRig Rig { get; private set; }

        public bool IsDead { get; private set; }
        public bool IsCelebrating { get; private set; }
        public bool IsMoving { get; private set; }

        private float _animClock;
        private float _attackSwingTimer;
        private float _hitFlashTimer;
        private float _dodgeTimer;
        private float _koProgress;
        private float _spawnPopTimer;
        private float _homeSign = 1f;

        private Transform _hpBarRoot;
        private Transform _hpBarFill;
        private float _hpRatio = 1f;

        public Vector3 WeaponTipWorldPos => Rig != null && Rig.WeaponTip != null
            ? Rig.WeaponTip.position
            : transform.position + Vector3.up * 1.4f;

        public Vector3 HeadWorldPos => Rig != null && Rig.Head != null
            ? Rig.Head.position + Vector3.up * 0.70f
            : transform.position + Vector3.up * 2.4f;

        public void SetMovingState(bool moving) => IsMoving = moving;

        public void Setup(CreatureAppearance appearance, bool isPlayerTeam, Vector3 startPos, string label = "")
        {
            if (Rig != null && Rig.Root != null) Destroy(Rig.Root.gameObject);
            if (_hpBarRoot != null) Destroy(_hpBarRoot.gameObject);

            IsPlayerTeam = isPlayerTeam;
            UnitLabel = label;
            Appearance = appearance.Sanitized();
            _homeSign = isPlayerTeam ? 1f : -1f;
            _animClock = Random.Range(0f, 6.28f);

            transform.position = startPos;
            transform.rotation = Quaternion.LookRotation(new Vector3(_homeSign, 0f, 0f));

            Rig = TabsCharacterBuilder.BuildCharacter(transform, Appearance, isPlayerTeam);
            BuildWorldHpBar(isPlayerTeam);

            IsDead = false;
            IsCelebrating = false;
            IsMoving = false;
            _attackSwingTimer = 0f;
            _hitFlashTimer = 0f;
            _dodgeTimer = 0f;
            _koProgress = 0f;
            _hpRatio = 1f;
            _spawnPopTimer = 0.28f;
        }

        private void BuildWorldHpBar(bool isPlayerTeam)
        {
            var barRoot = new GameObject("WorldHpBar").transform;
            barRoot.SetParent(transform, false);
            float barHeight = Rig != null && Rig.VisualHeight > 0.5f ? Rig.VisualHeight + 0.50f : 2.35f * Appearance.Scale;
            barRoot.localPosition = new Vector3(0f, barHeight, 0f);
            _hpBarRoot = barRoot;

            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "HpBg";
            Destroy(bg.GetComponent<Collider>());
            bg.transform.SetParent(barRoot, false);
            bg.transform.localScale = new Vector3(1.10f, 0.13f, 1f);
            bg.GetComponent<Renderer>().sharedMaterial = TabsCharacterBuilder.CreateMaterial(new Color(0.08f, 0.10f, 0.14f), 0.1f, 0f);

            var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fill.name = "HpFill";
            Destroy(fill.GetComponent<Collider>());
            fill.transform.SetParent(barRoot, false);
            fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            fill.transform.localScale = new Vector3(1.06f, 0.09f, 1f);
            Color fillCol = isPlayerTeam ? new Color(0.24f, 0.72f, 1.0f) : new Color(0.98f, 0.30f, 0.34f);
            fill.GetComponent<Renderer>().sharedMaterial = TabsCharacterBuilder.CreateMaterial(fillCol, 0.1f, 0f, emissive: true, emissionBoost: 0.7f);
            _hpBarFill = fill.transform;

            _hpBarRoot.gameObject.SetActive(false);
        }

        public void SetHpRatio(float ratio)
        {
            _hpRatio = Mathf.Clamp01(ratio);
            if (_hpBarRoot == null || _hpBarFill == null) return;
            bool show = !IsDead && _hpRatio < 0.995f;
            _hpBarRoot.gameObject.SetActive(show);
            if (show)
            {
                float w = 1.06f * _hpRatio;
                _hpBarFill.localScale = new Vector3(Mathf.Max(0.01f, w), 0.09f, 1f);
                _hpBarFill.localPosition = new Vector3(-(1.06f - w) * 0.5f, 0f, -0.01f);
            }
        }

        public float GetAttackRangeValue() => Appearance.IsRanged ? 9.5f : 1.55f + Appearance.Scale * 0.50f;

        public void TriggerAttackAnimation() => _attackSwingTimer = 0.32f;

        public void TriggerHitReaction(Vector3 knockDir, bool isCrit)
        {
            _hitFlashTimer = isCrit ? 0.20f : 0.12f;
            ApplyFlashColor(isCrit ? new Color(1f, 0.88f, 0.32f, 0.85f) : new Color(1f, 0.36f, 0.36f, 0.72f));
        }

        public void TriggerDodgeMiss() => _dodgeTimer = 0.26f;

        public void TriggerKo(Vector3 fallDirection)
        {
            IsDead = true;
            IsMoving = false;
            _koProgress = 0.001f;
            if (_hpBarRoot != null) _hpBarRoot.gameObject.SetActive(false);
        }

        public void TriggerVictory()
        {
            IsCelebrating = true;
            IsMoving = false;
        }

        private void Update()
        {
            if (Rig == null || Rig.BodyPivot == null) return;
            float dt = Time.deltaTime;
            _animClock += dt;

            if (_hpBarRoot != null && _hpBarRoot.gameObject.activeSelf)
            {
                if (_cachedMainCamera == null) _cachedMainCamera = Camera.main;
                if (_cachedMainCamera != null) _hpBarRoot.rotation = _cachedMainCamera.transform.rotation;
            }

            if (_spawnPopTimer > 0f)
            {
                _spawnPopTimer = Mathf.Max(0f, _spawnPopTimer - dt);
                float t = 1f - (_spawnPopTimer / 0.28f);
                float bounce = 1f + Mathf.Sin(t * Mathf.PI) * 0.18f;
                Rig.Root.localScale = Vector3.one * (Appearance.Scale * Mathf.Lerp(0.35f, 1f, t) * bounce);
            }

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= dt;
                if (_hitFlashTimer <= 0f) ApplyFlashColor(Color.clear);
            }

            if (Rig.AuraOrbitRoot != null)
            {
                Rig.AuraOrbitRoot.Rotate(Vector3.up, (65f + Appearance.ApplyIntensity * 55f) * dt, Space.Self);
            }

            if (Rig.LeftWing != null && Rig.RightWing != null)
            {
                float flap = Mathf.Sin(_animClock * (IsMoving ? 14f : 5.5f)) * 24f;
                Rig.LeftWing.localRotation = Quaternion.Euler(0f, flap, 0f);
                Rig.RightWing.localRotation = Quaternion.Euler(0f, -flap, 0f);
            }

            if (IsDead)
            {
                if (_koProgress < 1f)
                {
                    _koProgress = Mathf.Min(1f, _koProgress + dt * 2.8f);
                    float eased = 1f - Mathf.Pow(1f - _koProgress, 3f);
                    float bounce = Mathf.Sin(eased * Mathf.PI * 2f) * (1f - eased) * 8f;
                    Rig.BodyPivot.localRotation = Quaternion.Euler(-88f * eased + bounce, 0f, 22f * eased);
                    Rig.BodyPivot.localPosition = new Vector3(0f, Mathf.Lerp(0f, 0.35f, eased), -0.35f * eased);
                }
                return;
            }

            if (IsCelebrating)
            {
                float jump = Mathf.Abs(Mathf.Sin(_animClock * 6.5f)) * 0.50f;
                Rig.BodyPivot.localPosition = new Vector3(0f, jump, 0f);
                Rig.BodyPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(_animClock * 4f) * 18f, Mathf.Sin(_animClock * 6.5f) * 10f);
                if (Rig.RightArmPivot != null) Rig.RightArmPivot.localRotation = Quaternion.Euler(-140f + Mathf.Sin(_animClock * 12f) * 18f, 0f, 0f);
                if (Rig.LeftArmPivot != null) Rig.LeftArmPivot.localRotation = Quaternion.Euler(-130f - Mathf.Sin(_animClock * 12f) * 18f, 0f, 0f);
                return;
            }

            float speedFactor = Mathf.Clamp(Appearance.MoveSpeed / 5.0f, 0.65f, 1.75f);
            float wobbleFreq = IsMoving ? 12.5f * speedFactor : 3.0f;
            float wobbleAmp = IsMoving ? 10.0f : 2.4f;
            float leanForward = IsMoving ? 13f : 2f;
            float floatBob = Rig.IsFloating ? Mathf.Sin(_animClock * 3.8f) * 0.22f + 0.16f : (IsMoving ? Mathf.Abs(Mathf.Sin(_animClock * wobbleFreq)) * 0.11f : 0f);

            float dodgeTilt = 0f;
            if (_dodgeTimer > 0f)
            {
                _dodgeTimer = Mathf.Max(0f, _dodgeTimer - dt);
                dodgeTilt = Mathf.Sin((_dodgeTimer / 0.26f) * Mathf.PI) * 32f;
            }

            float attackLungeZ = 0f;
            float rightArmPitch = IsMoving ? Mathf.Sin(_animClock * wobbleFreq) * 40f : -14f + Mathf.Sin(_animClock * 2.5f) * 7f;
            float leftArmPitch = IsMoving ? -Mathf.Sin(_animClock * wobbleFreq) * 40f : -10f - Mathf.Sin(_animClock * 2.5f) * 7f;

            if (_attackSwingTimer > 0f)
            {
                _attackSwingTimer = Mathf.Max(0f, _attackSwingTimer - dt);
                float p = 1f - (_attackSwingTimer / 0.32f);
                if (Appearance.IsRanged)
                {
                    rightArmPitch = -88f + Mathf.Sin(p * Mathf.PI) * 24f;
                    attackLungeZ = -Mathf.Sin(p * Mathf.PI) * 0.16f;
                }
                else
                {
                    rightArmPitch = p < 0.35f
                        ? Mathf.Lerp(-30f, -155f, p / 0.35f)
                        : Mathf.Lerp(-155f, 45f, (p - 0.35f) / 0.65f);
                    if (Rig.IsDualWield) leftArmPitch = rightArmPitch * 0.85f;
                    attackLungeZ = Mathf.Sin(p * Mathf.PI) * 0.38f;
                    leanForward += Mathf.Sin(p * Mathf.PI) * 16f;
                }
            }

            Rig.BodyPivot.localPosition = new Vector3(0f, floatBob, attackLungeZ);
            Rig.BodyPivot.localRotation = Quaternion.Euler(leanForward, 0f, Mathf.Sin(_animClock * wobbleFreq) * wobbleAmp + dodgeTilt);

            if (Rig.RightArmPivot != null) Rig.RightArmPivot.localRotation = Quaternion.Euler(rightArmPitch, 0f, 8f);
            if (Rig.LeftArmPivot != null) Rig.LeftArmPivot.localRotation = Quaternion.Euler(leftArmPitch, 0f, -8f);

            float legSwing = IsMoving ? Mathf.Sin(_animClock * wobbleFreq) * 44f : 0f;
            if (Rig.LeftLegPivot != null) Rig.LeftLegPivot.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
            if (Rig.RightLegPivot != null) Rig.RightLegPivot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
            if (Rig.BackLeftLegPivot != null) Rig.BackLeftLegPivot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
            if (Rig.BackRightLegPivot != null) Rig.BackRightLegPivot.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
        }

        private void ApplyFlashColor(Color flash)
        {
            if (Rig == null || Rig.FlashableRenderers.Count == 0) return;
            if (_sharedPropBlock == null) _sharedPropBlock = new MaterialPropertyBlock();
            _sharedPropBlock.SetColor(FlashColorPropId, flash);
            for (int i = 0; i < Rig.FlashableRenderers.Count; i++)
            {
                MeshRenderer mr = Rig.FlashableRenderers[i];
                if (mr != null) mr.SetPropertyBlock(_sharedPropBlock);
            }
        }
    }
}
