using System;
using FlameAndBlame.Core;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Juice
{
    public sealed class JuiceFeedbackService : IInitializable, IDisposable
    {
        private const int PoolSize = 6;

        private readonly SignalBus _signalBus;
        private readonly ProceduralSoundBank _soundBank;
        private readonly CameraJuiceController _cameraJuice;
        private readonly JuiceConfig _config;

        private GameObject _audioRoot;
        private AudioSource _waterLoopSource;
        private AudioSource[] _oneShotPool;
        private int _poolIndex;
        private float _lastPropSoundTime = -10f;

        public JuiceFeedbackService(
            SignalBus signalBus,
            ProceduralSoundBank soundBank,
            [InjectOptional] CameraJuiceController cameraJuice,
            JuiceConfig config)
        {
            _signalBus = signalBus;
            _soundBank = soundBank;
            _cameraJuice = cameraJuice;
            _config = config;
        }

        public void Initialize()
        {
            _audioRoot = new GameObject("JuiceAudioPool");

            _waterLoopSource = _audioRoot.AddComponent<AudioSource>();
            _waterLoopSource.clip = _soundBank.WaterLoopClip;
            _waterLoopSource.loop = true;
            _waterLoopSource.playOnAwake = false;
            _waterLoopSource.spatialBlend = 0f;
            _waterLoopSource.volume = 0f;

            _oneShotPool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject child = new GameObject($"OneShot_{i}");
                child.transform.SetParent(_audioRoot.transform, false);
                AudioSource src = child.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0.65f;
                src.minDistance = 2f;
                src.maxDistance = 28f;
                _oneShotPool[i] = src;
            }

            _signalBus.Subscribe<WaterSprayTickSignal>(HandleWaterSprayTick);
            _signalBus.Subscribe<PlayerSlamSignal>(HandlePlayerSlam);
            _signalBus.Subscribe<PropImpactSignal>(HandlePropImpact);
            _signalBus.Subscribe<GasExplosionSignal>(HandleGasExplosion);
            _signalBus.Subscribe<FireExtinguishedOneSignal>(HandleFireExtinguishedOne);
            _signalBus.Subscribe<AllFiresExtinguishedSignal>(HandleAllFiresExtinguished);
            _signalBus.Subscribe<AllObjectivesCompletedSignal>(HandleAllObjectivesCompleted);
            _signalBus.Subscribe<RescueTargetSavedSignal>(HandleRescueTargetSaved);
            _signalBus.Subscribe<RescueHitSignal>(HandleRescueHit);
            _signalBus.Subscribe<PlayerLandedSignal>(HandlePlayerLanded);
            _signalBus.Subscribe<TrampolineBounceSignal>(HandleTrampolineBounce);
            _signalBus.Subscribe<FloorBreachedSignal>(HandleFloorBreached);
            _signalBus.Subscribe<AxeSwungSignal>(HandleAxeSwung);
            _signalBus.Subscribe<StructureCharredSignal>(HandleStructureCharred);
            _signalBus.Subscribe<StructureCollapsedSignal>(HandleStructureCollapsed);
            _signalBus.Subscribe<FireIgnitedSignal>(HandleFireIgnited);
        }

        public void Dispose()
        {
            _signalBus.TryUnsubscribe<WaterSprayTickSignal>(HandleWaterSprayTick);
            _signalBus.TryUnsubscribe<PlayerSlamSignal>(HandlePlayerSlam);
            _signalBus.TryUnsubscribe<PropImpactSignal>(HandlePropImpact);
            _signalBus.TryUnsubscribe<GasExplosionSignal>(HandleGasExplosion);
            _signalBus.TryUnsubscribe<FireExtinguishedOneSignal>(HandleFireExtinguishedOne);
            _signalBus.TryUnsubscribe<AllFiresExtinguishedSignal>(HandleAllFiresExtinguished);
            _signalBus.TryUnsubscribe<AllObjectivesCompletedSignal>(HandleAllObjectivesCompleted);
            _signalBus.TryUnsubscribe<RescueTargetSavedSignal>(HandleRescueTargetSaved);
            _signalBus.TryUnsubscribe<RescueHitSignal>(HandleRescueHit);
            _signalBus.TryUnsubscribe<PlayerLandedSignal>(HandlePlayerLanded);
            _signalBus.TryUnsubscribe<TrampolineBounceSignal>(HandleTrampolineBounce);
            _signalBus.TryUnsubscribe<FloorBreachedSignal>(HandleFloorBreached);
            _signalBus.TryUnsubscribe<AxeSwungSignal>(HandleAxeSwung);
            _signalBus.TryUnsubscribe<StructureCharredSignal>(HandleStructureCharred);
            _signalBus.TryUnsubscribe<StructureCollapsedSignal>(HandleStructureCollapsed);
            _signalBus.TryUnsubscribe<FireIgnitedSignal>(HandleFireIgnited);

            if (_audioRoot != null)
            {
                UnityEngine.Object.Destroy(_audioRoot);
                _audioRoot = null;
            }
        }

        private void HandleWaterSprayTick(WaterSprayTickSignal signal)
        {
            if (_waterLoopSource != null)
            {
                if (signal.IsSpraying)
                {
                    if (!_waterLoopSource.isPlaying)
                    {
                        _waterLoopSource.Play();
                    }
                    _waterLoopSource.volume = Mathf.Lerp(0.28f, 0.55f, signal.Pressure01);
                    _waterLoopSource.pitch = Mathf.Lerp(0.95f, 1.28f, signal.Pressure01);
                }
                else if (_waterLoopSource.isPlaying)
                {
                    _waterLoopSource.Stop();
                }
            }

            if (signal.IsSpraying && _cameraJuice != null && _config != null)
            {
                _cameraJuice.AddTrauma(_config.recoilShakeIntensity * (0.4f + signal.Pressure01 * 0.6f));
                _cameraJuice.SetRecoilBoost(0.35f + signal.Pressure01 * 0.65f);
            }
        }

        private void HandlePlayerSlam(PlayerSlamSignal signal)
        {
            if (_cameraJuice != null && _config != null)
            {
                _cameraJuice.AddTrauma(_config.slamShakeIntensity);
            }

            PlayWorldClip(_soundBank.PropImpactClip, signal.WorldPos, 0.85f, 0.82f);
        }

        private void HandlePropImpact(PropImpactSignal signal)
        {
            if (Time.time - _lastPropSoundTime < 0.08f)
            {
                return;
            }

            _lastPropSoundTime = Time.time;
            float vol = Mathf.Clamp(signal.ImpulseStrength / 14f, 0.25f, 0.85f);
            float pitch = UnityEngine.Random.Range(0.85f, 1.18f);
            PlayWorldClip(_soundBank.PropImpactClip, signal.WorldPos, vol, pitch);
        }

        private void HandleAxeSwung(AxeSwungSignal signal)
        {
            if (signal.HitSomething)
            {
                PlayWorldClip(_soundBank.AxeChopClip, signal.HitPoint, 0.9f, UnityEngine.Random.Range(0.92f, 1.12f));
                if (_cameraJuice != null)
                {
                    _cameraJuice.AddTrauma(signal.HitWood ? 0.24f : 0.16f);
                }
            }
            else
            {
                PlayWorldClip(_soundBank.AxeSwingClip, signal.HitPoint, 0.65f, UnityEngine.Random.Range(0.95f, 1.08f));
            }
        }

        private void HandleGasExplosion(GasExplosionSignal signal)
        {
            if (_cameraJuice != null && _config != null)
            {
                _cameraJuice.AddTrauma(_config.explosionShakeIntensity);
            }

            PlayWorldClip(_soundBank.ExplosionClip, signal.WorldPos, 1f, UnityEngine.Random.Range(0.92f, 1.06f));
        }

        private void HandleFireExtinguishedOne(FireExtinguishedOneSignal signal)
        {
            PlayWorldClip(_soundBank.SteamClip, signal.WorldPos, 0.8f, UnityEngine.Random.Range(0.95f, 1.15f));
        }

        private void HandleAllFiresExtinguished()
        {
            PlayUiClip(_soundBank.SteamClip, 0.7f);
        }

        private void HandleAllObjectivesCompleted()
        {
            PlayUiClip(_soundBank.VictoryChimeClip, 0.9f);
        }

        private void HandleRescueTargetSaved(RescueTargetSavedSignal signal)
        {
            PlayUiClip(_soundBank.RescueSavedClip, 0.85f);
        }

        private void HandleRescueHit(RescueHitSignal signal)
        {
            if (signal.Kind == RescueTargetKind.Cat)
            {
                PlayWorldClip(_soundBank.CatMeowClip, signal.WorldPos, 0.85f, UnityEngine.Random.Range(0.95f, 1.15f));
            }
            else
            {
                PlayWorldClip(_soundBank.RagdollThudClip, signal.WorldPos, 0.8f, UnityEngine.Random.Range(0.9f, 1.12f));
            }
        }

        private void HandlePlayerLanded(PlayerLandedSignal signal)
        {
            float dip = Mathf.Clamp((signal.FallSpeed - 8f) * 0.032f, 0.14f, 0.36f);
            if (_cameraJuice != null)
            {
                _cameraJuice.AddLandingDip(dip);
                _cameraJuice.AddTrauma(Mathf.Clamp(dip * 1.1f, 0.15f, 0.42f));
            }

            PlayWorldClip(_soundBank.HardLandClip, signal.WorldPos, 0.88f, UnityEngine.Random.Range(0.92f, 1.06f));
        }

        private void HandleTrampolineBounce(TrampolineBounceSignal signal)
        {
            PlayWorldClip(_soundBank.TrampolineBoingClip, signal.WorldPos, 0.88f, UnityEngine.Random.Range(0.95f, 1.12f));
            if (signal.IsPlayer && _cameraJuice != null)
            {
                _cameraJuice.SetRecoilBoost(0.55f);
                _cameraJuice.AddTrauma(0.14f);
            }
        }

        private void HandleFloorBreached(FloorBreachedSignal signal)
        {
            if (_cameraJuice != null)
            {
                _cameraJuice.AddTrauma(0.35f);
            }

            PlayWorldClip(_soundBank.WoodBreakClip, signal.WorldPos, 0.95f, UnityEngine.Random.Range(0.92f, 1.08f));
        }

        private void HandleStructureCharred(StructureCharredSignal signal)
        {
            PlayWorldClip(_soundBank.WoodBreakClip, signal.WorldPos, 0.55f, UnityEngine.Random.Range(0.68f, 0.78f));
        }

        private void HandleStructureCollapsed(StructureCollapsedSignal signal)
        {
            if (_cameraJuice != null)
            {
                _cameraJuice.AddTrauma(0.30f);
            }

            PlayWorldClip(_soundBank.WoodBreakClip, signal.WorldPos, 0.92f, UnityEngine.Random.Range(0.88f, 1.04f));
        }

        private void HandleFireIgnited(FireIgnitedSignal signal)
        {
            PlayWorldClip(_soundBank.SteamClip, signal.WorldPos, 0.60f, UnityEngine.Random.Range(0.50f, 0.62f));
        }

        private void PlayWorldClip(AudioClip clip, Vector3 position, float volume, float pitch)
        {
            if (clip == null || _oneShotPool == null || _oneShotPool.Length == 0)
            {
                return;
            }

            AudioSource src = _oneShotPool[_poolIndex];
            _poolIndex = (_poolIndex + 1) % _oneShotPool.Length;
            if (src == null)
            {
                return;
            }

            src.transform.position = position;
            src.spatialBlend = 0.65f;
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
        }

        private void PlayUiClip(AudioClip clip, float volume)
        {
            if (clip == null || _oneShotPool == null || _oneShotPool.Length == 0)
            {
                return;
            }

            AudioSource src = _oneShotPool[_poolIndex];
            _poolIndex = (_poolIndex + 1) % _oneShotPool.Length;
            if (src == null)
            {
                return;
            }

            src.spatialBlend = 0f;
            src.pitch = 1f;
            src.PlayOneShot(clip, volume);
        }
    }
}
