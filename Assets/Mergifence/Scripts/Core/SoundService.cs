using UnityEngine;

namespace Mergifence.Core
{
    /// <summary>
    /// 프로젝트 내 기존 사운드 에셋(BGM/SFX)을 깔끔하게 재생하는 경량 오디오 서비스.
    /// </summary>
    public class SoundService : MonoBehaviour
    {
        [SerializeField] private AudioClip[] bgmClips;
        [SerializeField] private AudioClip clickClip;
        [SerializeField] private AudioClip spawnClip;
        [SerializeField] private AudioClip holdClip;

        private AudioSource _bgmSource;
        private AudioSource _sfxSource;
        private AudioSource _holdSource;
        private int _bgmIndex;
        public bool IsMuted { get; private set; }

        public void ConfigureClips(AudioClip[] bgms, AudioClip click, AudioClip spawn, AudioClip hold)
        {
            bgmClips = bgms;
            clickClip = click;
            spawnClip = spawn;
            holdClip = hold;
        }

        private void Awake()
        {
            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.loop = false;
            _bgmSource.volume = 0.28f;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.volume = 0.55f;

            _holdSource = gameObject.AddComponent<AudioSource>();
            _holdSource.loop = true;
            _holdSource.playOnAwake = false;
            _holdSource.volume = 0.35f;
        }

        private void Start()
        {
            PlayNextBgm();
        }

        private void Update()
        {
            if (!IsMuted && bgmClips != null && bgmClips.Length > 0 && !_bgmSource.isPlaying)
            {
                PlayNextBgm();
            }
        }

        private void PlayNextBgm()
        {
            if (bgmClips == null || bgmClips.Length == 0) return;
            _bgmIndex = (_bgmIndex + Random.Range(1, bgmClips.Length + 1)) % bgmClips.Length;
            _bgmSource.clip = bgmClips[_bgmIndex];
            if (!IsMuted && _bgmSource.clip != null) _bgmSource.Play();
        }

        public void ToggleMute()
        {
            IsMuted = !IsMuted;
            _bgmSource.mute = IsMuted;
            _sfxSource.mute = IsMuted;
            _holdSource.mute = IsMuted;
        }

        public void PlayClick()
        {
            if (!IsMuted && clickClip != null) _sfxSource.PlayOneShot(clickClip);
        }

        public void PlaySpawn()
        {
            if (!IsMuted && spawnClip != null) _sfxSource.PlayOneShot(spawnClip);
        }

        public void PlayHold()
        {
            if (IsMuted || holdClip == null) return;
            _holdSource.clip = holdClip;
            if (!_holdSource.isPlaying) _holdSource.Play();
        }

        public void StopHold()
        {
            if (_holdSource != null && _holdSource.isPlaying) _holdSource.Stop();
        }
    }
}
