
using System.Collections;
using UnityEngine;

/// <summary>
/// Controls the landing platform entrance animation.
/// Makes the platform emerge from below its final position
/// and settle into place with a small scale bounce.
/// </summary>
public class PlatformEntranceAnimation : MonoBehaviour
{
    #region Inspector Fields

    [Header("Movement Settings")]

    [Tooltip("Distance from below the final position where the platform starts.")]
    [Min(0f)]
    [SerializeField] private float _riseDistance = 0.3f;

    [Tooltip("Duration of the upward entrance movement.")]
    [Min(0.1f)]
    [SerializeField] private float _riseDuration = 0.55f;

    [Header("Scale Settings")]

    [Tooltip("Initial scale multiplier when the platform appears.")]
    [Range(0.01f, 1f)]
    [SerializeField] private float _startingScale = 0.65f;

    [Tooltip("Scale multiplier reached before settling.")]
    [Range(1f, 1.2f)]
    [SerializeField] private float _popScale = 1.08f;

    [Tooltip("Duration of the final settling animation.")]
    [Min(0.01f)]
    [SerializeField] private float _settleDuration = 0.12f;

    #endregion

    #region Private Variables

    private Vector3 _initialPosition;
    private Vector3 _initialScale;

    private Coroutine _animationCoroutine;

    private bool _isComplete;

    #endregion

    #region Properties

    /// <summary>
    /// Indicates whether the platform entrance animation has finished.
    /// </summary>
    public bool IsComplete
    {
        get { return _isComplete; }
    }

    #endregion

    #region Unity Lifecycle

    private void Awake()
    {
        _initialPosition = transform.localPosition;
        _initialScale = transform.localScale;
    }

    #endregion

    #region Animation Control

    /// <summary>
    /// Starts the platform entrance animation.
    /// </summary>
    public void Play()
    {
        if (_animationCoroutine != null)
        {
            StopCoroutine(_animationCoroutine);
            _animationCoroutine = null;
        }

        _isComplete = false;

        transform.localPosition =
            _initialPosition + Vector3.down * _riseDistance;

        transform.localScale =
            _initialScale * _startingScale;

        _animationCoroutine = StartCoroutine(AnimateEntrance());
    }

    #endregion

    #region Animation

    /// <summary>
    /// Moves and scales the platform into its final position.
    /// </summary>
    private IEnumerator AnimateEntrance()
    {
        Vector3 _startingPosition = transform.localPosition;
        Vector3 _popPosition = _initialPosition;

        Vector3 _startingVisualScale =
            _initialScale * _startingScale;

        Vector3 _popVisualScale =
            _initialScale * _popScale;

        float _elapsedTime = 0f;

        // PHASE 1: Rise and grow.
        while (_elapsedTime < _riseDuration)
        {
            _elapsedTime += Time.deltaTime;

            float _progress = Mathf.Clamp01(
                _elapsedTime / _riseDuration
            );

            float _smoothProgress = Mathf.SmoothStep(
                0f,
                1f,
                _progress
            );

            transform.localPosition = Vector3.Lerp(
                _startingPosition,
                _popPosition,
                _smoothProgress
            );

            transform.localScale = Vector3.Lerp(
                _startingVisualScale,
                _popVisualScale,
                _smoothProgress
            );

            yield return null;
        }

        transform.localPosition = _initialPosition;

        // PHASE 2: Settle to the original size.
        _elapsedTime = 0f;

        while (_elapsedTime < _settleDuration)
        {
            _elapsedTime += Time.deltaTime;

            float _progress = Mathf.Clamp01(
                _elapsedTime / _settleDuration
            );

            float _smoothProgress = Mathf.SmoothStep(
                0f,
                1f,
                _progress
            );

            transform.localScale = Vector3.Lerp(
                _popVisualScale,
                _initialScale,
                _smoothProgress
            );

            yield return null;
        }

        // Restore the exact original transform values.
        transform.localPosition = _initialPosition;
        transform.localScale = _initialScale;

        _animationCoroutine = null;
        _isComplete = true;
    }

    #endregion
}
