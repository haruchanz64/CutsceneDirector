using CutsceneDirector.Runtime.Core;
using UnityEngine;

namespace CutsceneDirector.Runtime.Presentation
{
    /// <summary>
    /// Built-in <see cref="AudioSource"/>-based implementation of <see cref="ICutsceneAudioPresenter"/>
    /// supporting one-shot SFX and smooth BGM fading.
    /// </summary>
    public sealed class BuiltInCutsceneAudioPlayer : MonoBehaviour, ICutsceneAudioPresenter
    {
        private AudioSource _sfxSource;
        private AudioSource _bgmSource;
        private float _bgmTargetVolume;
        private float _bgmFadeSpeed;
        private bool _stopBgmWhenSilent;

        private void Awake()
        {
            EnsureSources();
        }

        private void Update()
        {
            if (_bgmSource == null || _bgmFadeSpeed <= 0f)
            {
                return;
            }

            _bgmSource.volume = Mathf.MoveTowards(_bgmSource.volume, _bgmTargetVolume, _bgmFadeSpeed * Time.unscaledDeltaTime);
            if (Mathf.Approximately(_bgmSource.volume, _bgmTargetVolume))
            {
                _bgmFadeSpeed = 0f;
                if (_stopBgmWhenSilent && _bgmTargetVolume <= 0.001f)
                {
                    _bgmSource.Stop();
                    _stopBgmWhenSilent = false;
                }
            }
        }

        public void PlaySfx(AudioClip clip, float volume, float pitch)
        {
            if (clip == null)
            {
                return;
            }

            EnsureSources();
            _sfxSource.pitch = Mathf.Clamp(pitch, 0.25f, 3f);
            _sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        public void PlayBgm(AudioClip clip, float volume, float fadeSeconds, bool loop)
        {
            if (clip == null)
            {
                return;
            }

            EnsureSources();
            _bgmSource.clip = clip;
            _bgmSource.loop = loop;
            _stopBgmWhenSilent = false;
            _bgmTargetVolume = Mathf.Clamp01(volume);

            if (fadeSeconds <= 0.01f)
            {
                _bgmSource.volume = _bgmTargetVolume;
                _bgmFadeSpeed = 0f;
            }
            else
            {
                _bgmSource.volume = 0f;
                _bgmFadeSpeed = _bgmTargetVolume / fadeSeconds;
            }

            _bgmSource.Play();
        }

        public void StopBgm(float fadeSeconds)
        {
            if (_bgmSource == null || !_bgmSource.isPlaying)
            {
                return;
            }

            if (fadeSeconds <= 0.01f)
            {
                _bgmSource.Stop();
                _bgmFadeSpeed = 0f;
                _stopBgmWhenSilent = false;
                return;
            }

            _bgmTargetVolume = 0f;
            _bgmFadeSpeed = Mathf.Max(0.01f, _bgmSource.volume / fadeSeconds);
            _stopBgmWhenSilent = true;
        }

        private void EnsureSources()
        {
            if (_sfxSource == null)
            {
                _sfxSource = gameObject.AddComponent<AudioSource>();
                _sfxSource.playOnAwake = false;
            }

            if (_bgmSource == null)
            {
                _bgmSource = gameObject.AddComponent<AudioSource>();
                _bgmSource.playOnAwake = false;
                _bgmSource.loop = true;
            }
        }
    }
}
