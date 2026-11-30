using System;
using System.Collections.Generic;
using System.ComponentModel;
using AlicizaX;
using AlicizaX.UI.Runtime;
using PrimeTween;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.UI;

[assembly: AlwaysLinkAssembly]

namespace AlicizaXTemplate.UI
{
    [Preserve, DisplayName("PrimeTween")]
    public sealed class PrimeTweenUIAnimationAdapter : IUIBatchedAnimationAdapter
    {
        public IUIAnimationBatchClock CreateBatchClock(float duration, bool useUnscaledTime)
        {
            var clock = MemoryPool.Acquire<BatchClock>();
            clock.Start(duration, useUnscaledTime);
            return clock;
        }

        private sealed class BatchClock : MemoryObject, IUIAnimationBatchClock
        {
            private Tween _tween;
            private float _elapsed;
            private float _duration;

            public BatchClock() { }

            internal void Start(float duration, bool useUnscaledTime)
            {
                _duration = duration;
                var settings = new TweenSettings(duration, Ease.Linear, useUnscaledTime: useUnscaledTime,
                    updateType: UpdateType.Update);
                _tween = Tween.Custom(this, 0f, duration, settings, static (clock, time) => clock._elapsed = time);
            }

            public bool TryGetTime(out float time)
            {
                time = _elapsed;
                return time >= _duration || _tween.isAlive;
            }

            public void Dispose()
            {
                _tween.Stop();
                MemoryPool.Release(this);
            }

            public override void Clear()
            {
                _tween = default;
                _elapsed = 0f;
            }
        }

        public IUIAnimationPlayback Create(UIAnimationClips clips)
        {
            var playback = MemoryPool.Acquire<Playback>();
            if (playback.Build(clips)) return playback;
            MemoryPool.Release(playback);
            return null;
        }

        private sealed class Playback : MemoryObject, IUIAnimationPlayback
        {
            private static readonly Action<Playback> OnTweenCompleted = static playback => playback._remaining--;
            private Sequence _sequence;
            private List<Tween> _tweens;
            private List<CustomClip> _customClips;
            private float _duration;
            private float _time;
            private int _remaining;
            private bool _independent;

            public Playback() { }

            public UIAnimationPlaybackStatus Status
            {
                get
                {
                    if (_remaining == 0) return UIAnimationPlaybackStatus.Completed;
                    if (!_independent)
                        return _sequence.isAlive ? UIAnimationPlaybackStatus.Playing : UIAnimationPlaybackStatus.Stopped;

                    int alive = 0;
                    for (int i = 0; i < _tweens.Count; i++)
                    {
                        if (_tweens[i].isAlive) alive++;
                    }
                    return alive == _remaining ? UIAnimationPlaybackStatus.Playing : UIAnimationPlaybackStatus.Stopped;
                }
            }

            internal bool Build(UIAnimationClips clips)
            {
                _independent = !clips.RequiresSampling && clips.HasOneClipPerTrack;
                for (int i = 0; i < clips.Count; i++)
                {
                    UIAnimationClip clip = clips[i];
                    if (clip.Duration <= 0f || clip.Target == null) continue;
                    if (_independent)
                    {
                        Tween tween = CreateTween(in clip, clips.UseUnscaledTime);
                        if (!tween.isAlive) continue;
                        (_tweens ??= new List<Tween>(clips.Count)).Add(
                            tween.OnComplete(this, OnTweenCompleted, warnIfTargetDestroyed: false));
                        _remaining++;
                        continue;
                    }
                    if (!_sequence.isAlive)
                        _sequence = Sequence.Create(useUnscaledTime: clips.UseUnscaledTime, updateType: UpdateType.Update);
                    _sequence.Insert(clip.Start, CreateTween(in clip, clips.UseUnscaledTime));
                }

                if (_independent) return _remaining > 0;
                if (!_sequence.isAlive) return false;
                _remaining = 1;
                if (clips.RequiresSampling)
                {
                    _sequence.isPaused = true;
                    _duration = _sequence.duration;
                }
                else
                {
                    _sequence.OnComplete(this, OnTweenCompleted, warnIfTargetDestroyed: false);
                }
                return true;
            }

            public bool Sample(float time)
            {
                Sequence sequence = _sequence;
                if (!sequence.isAlive) return false;
                time = Mathf.Min(time, _duration);
                if (time == _time) return true;
                _time = time;
                sequence.elapsedTimeTotal = time;
                return sequence.isAlive;
            }

            private Tween CreateTween(in UIAnimationClip clip, bool useUnscaledTime)
            {
                var settings = new TweenSettings(clip.Duration, MapEase(clip.Ease),
                    startDelay: _independent ? clip.Start : 0f,
                    useUnscaledTime: _independent && useUnscaledTime, updateType: UpdateType.Update);
                switch (clip.Action.AnimationProperty)
                {
                    case UIAnimationProperty.AnchoredPosition:
                        return Tween.UIAnchoredPosition((RectTransform)clip.Target,
                            new TweenSettings<Vector2>(clip.From, clip.To, settings));
                    case UIAnimationProperty.SizeDelta:
                        return Tween.UISizeDelta((RectTransform)clip.Target,
                            new TweenSettings<Vector2>(clip.From, clip.To, settings));
                    case UIAnimationProperty.LocalPosition:
                        return Tween.LocalPosition((Transform)clip.Target,
                            new TweenSettings<Vector3>(clip.From, clip.To, settings));
                    case UIAnimationProperty.LocalScale:
                        return Tween.Scale((Transform)clip.Target,
                            new TweenSettings<Vector3>(clip.From, clip.To, settings));
                    case UIAnimationProperty.LocalRotation:
                        return Tween.LocalRotation((Transform)clip.Target,
                            new TweenSettings<Quaternion>(Rotation(clip.From), Rotation(clip.To), settings));
                    case UIAnimationProperty.CanvasGroupAlpha when CanUseAlpha(in clip, clip.From.x, clip.To.x):
                        return Tween.Alpha((CanvasGroup)clip.Target,
                            new TweenSettings<float>(clip.From.x, clip.To.x, settings));
                    case UIAnimationProperty.GraphicColor when CanUseAlpha(in clip, clip.From.w, clip.To.w):
                        return Tween.Color((Graphic)clip.Target,
                            new TweenSettings<Color>(clip.From, clip.To, settings));
                    case UIAnimationProperty.GraphicAlpha when CanUseAlpha(in clip, clip.From.w, clip.To.w):
                        return Tween.Alpha((Graphic)clip.Target,
                            new TweenSettings<float>(clip.From.w, clip.To.w, settings));
                    case UIAnimationProperty.ImageFillAmount:
                        return Tween.UIFillAmount((Image)clip.Target,
                            new TweenSettings<float>(clip.From.x, clip.To.x, settings));
                    default:
                        var custom = MemoryPool.Acquire<CustomClip>();
                        custom.Clip = clip;
                        (_customClips ??= new List<CustomClip>()).Add(custom);
                        return Tween.Custom(custom, new TweenSettings<float>(0f, 1f, settings),
                            static (target, value) => target.Write(value));
                }
            }

            public void Dispose()
            {
                if (_independent)
                {
                    foreach (Tween tween in _tweens) tween.Stop();
                }
                else
                {
                    _sequence.Stop();
                }
                MemoryPool.Release(this);
            }

            public override void Clear()
            {
                _sequence = default;
                _time = 0f;
                _remaining = 0;
                _tweens?.Clear();
                if (_customClips == null) return;
                foreach (CustomClip custom in _customClips) MemoryPool.Release(custom);
                _customClips.Clear();
            }
        }

        private sealed class CustomClip : MemoryObject
        {
            internal UIAnimationClip Clip;

            public CustomClip() { }

            internal void Write(float progress)
            {
                UIAnimationClip clip = Clip;
                if (clip.Target != null)
                    clip.Action.Write(clip.Target, clip.Action.Interpolate(clip.From, clip.To, progress));
            }

            public override void Clear() => Clip = default;
        }

        private static Quaternion Rotation(Vector4 value) => new(value.x, value.y, value.z, value.w);

        private static bool CanUseAlpha(in UIAnimationClip clip, float from, float to) =>
            clip.Ease != UITransitionEase.OutBack && from >= 0f && from <= 1f && to >= 0f && to <= 1f;

        private static Ease MapEase(UITransitionEase ease) => ease switch
        {
            UITransitionEase.InQuad => Ease.InQuad,
            UITransitionEase.OutQuad => Ease.OutQuad,
            UITransitionEase.InCubic => Ease.InCubic,
            UITransitionEase.OutCubic => Ease.OutCubic,
            UITransitionEase.InOutCubic => Ease.InOutCubic,
            UITransitionEase.OutBack => Ease.OutBack,
            _ => Ease.Linear,
        };
    }
}
