
using System.Collections;
using UnityEngine;

public class SpikeAnimation : MonoBehaviour
{
    #region Inspector Fields

    [Header("Animation Settings")]

    [Tooltip("Duration of the spike appearance animation.")]
    [SerializeField] private float _riseDuration = 0.25f;

    [Tooltip("Duration of the spike disappearance animation.")]
    [SerializeField] private float _fallDuration = 0.3f;

    [Tooltip("How much the spike grows beyond its normal size before settling.")]
    [SerializeField] private float _popOvershoot = 1.12f;

    [Header("Timing Settings")]

    [Tooltip("How long the spike stays visible.")]
    [SerializeField] private float _holdDuration = 0.5f;

    [Tooltip("Delay before the next appearance.")]
    [SerializeField] private float _waitDuration = 2f;

    [Header("Particle Effects")]

    [Tooltip("Particles emitted from the tip of the spike.")]
    [SerializeField] private ParticleSystem _tipParticles;

    #endregion

    #region Private Variables

    private Vector3 _initialScale;

    #endregion

    #region Unity Lifecycle

    private void Start()
    {
        // Store the original scale of the spike visual.
        _initialScale = transform.localScale;

        // Start completely hidden.
        transform.localScale = Vector3.zero;

        if (_tipParticles != null)
        {
            _tipParticles.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );
        }

        StartCoroutine(SpikeCycle());
    }

    #endregion

    #region Animation Methods

    /// <summary>
    /// Controls the complete spike appearance and disappearance cycle.
    /// </summary>
    private IEnumerator SpikeCycle()
    {
        while (true)
        {
            // Start the tip particles.
            if (_tipParticles != null)
            {
                _tipParticles.Play();
            }

            // Grow slightly beyond the normal size.
            yield return ScaleSpike(
                _initialScale * _popOvershoot,
                _riseDuration * 0.75f
            );

            // Settle back to the original size.
            yield return ScaleSpike(
                _initialScale,
                _riseDuration * 0.25f
            );

            // Remain visible.
            yield return new WaitForSeconds(_holdDuration);

            // Stop emitting particles.
            if (_tipParticles != null)
            {
                _tipParticles.Stop(
                    true,
                    ParticleSystemStopBehavior.StopEmitting
                );
            }

            // Shrink completely.
            yield return ScaleSpike(
                Vector3.zero,
                _fallDuration
            );

            // Wait before the next cycle.
            yield return new WaitForSeconds(_waitDuration);

            if (_tipParticles != null)
            {
                _tipParticles.Stop(
                    true,
                    ParticleSystemStopBehavior.StopEmittingAndClear
                );
            }
        }
    }

    /// <summary>
    /// Smoothly changes the local scale of the spike visual.
    /// </summary>
    private IEnumerator ScaleSpike(
        Vector3 _targetScale,
        float _duration
    )
    {
        Vector3 _startScale = transform.localScale;

        float _elapsedTime = 0f;

        _duration = Mathf.Max(_duration, 0.01f);

        while (_elapsedTime < _duration)
        {
            _elapsedTime += Time.deltaTime;

            float _progress = Mathf.Clamp01(
                _elapsedTime / _duration
            );

            _progress = Mathf.SmoothStep(
                0f,
                1f,
                _progress
            );

            transform.localScale = Vector3.Lerp(
                _startScale,
                _targetScale,
                _progress
            );

            yield return null;
        }

        transform.localScale = _targetScale;
    }

    #endregion
}
