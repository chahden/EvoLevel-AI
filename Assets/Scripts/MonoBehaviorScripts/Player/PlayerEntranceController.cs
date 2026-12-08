using System.Collections;
using UnityEngine;

/// <summary>
/// Controls the player's entrance sequence.
/// Keeps the player at its landing position while its appearance emerges in depth,
/// plays the landing wave, and enables movement when complete.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(PlayerMovement))]
public class PlayerEntranceController : MonoBehaviour
{
    #region Inspector Fields

    [Header("Entrance Settings")]

    [Tooltip("Settings asset containing the player's entrance animation duration.")]
    [SerializeField] private PlayerEntranceSettings _entranceSettings;

    [Header("Appearance Animation")]

    [Tooltip("Small scale multiplier used when the player first appears.")]
    [Range(0.01f, 0.25f)]
    [SerializeField] private float _initialScaleMultiplier = 0.05f;

    [Tooltip("Initial local Z rotation in degrees, relative to the appearance's original rotation.")]
    [Range(-45f, 45f)]
    [SerializeField] private float _initialRotationDegrees = 12f;

    [Tooltip("Duration in seconds for the appearance to rotate back to its original orientation.")]
    [Min(0.01f)]
    [SerializeField] private float _rotationDuration = 0.75f;

    [Tooltip("Amount of horizontal expansion and vertical compression on landing.")]
    [Range(0f, 0.5f)]
    [SerializeField] private float _squashIntensity = 0.12f;

    [Tooltip("Amount of vertical stretch immediately before landing.")]
    [Range(0f, 0.5f)]
    [SerializeField] private float _stretchIntensity = 0.1f;

    [Tooltip("Amount of scale overshoot after the landing squash.")]
    [Range(0f, 0.5f)]
    [SerializeField] private float _bounceIntensity = 0.06f;

    [Tooltip("Depth distance behind the final appearance position.")]
    [Min(0f)]
    [SerializeField] private float _depthOffset = 0.35f;

    #endregion

    #region Private Variables

    private Rigidbody2D _playerRigidbody;
    private PlayerMovement _playerMovement;
    private Transform _playerAppearance;
    private PlayerAuraFollow _playerAuraFollow;
    private Vector3 _appearanceEntrancePosition;
    private Vector3 _appearanceOriginalPosition;
    private Quaternion _appearanceOriginalRotation;
    private Vector3 _appearanceOriginalScale;
    private Quaternion _appearanceEntranceRotation;
    private bool _shouldEnableAuraFollow;

    private Coroutine _entranceCoroutine;
    private int _entranceSequenceId;
    private bool _isLandingWaveComplete;
    private bool _isEntranceComplete;

    #endregion

    #region Initialization

    /// <summary>
    /// Retrieves required components, caches the appearance transform,
    /// and disables player movement before the entrance begins.
    /// </summary>
    private void Awake()
    {
        _playerRigidbody = GetComponent<Rigidbody2D>();
        _playerMovement = GetComponent<PlayerMovement>();
        _playerAppearance = FindPlayerAppearance();
        _playerAuraFollow = GetComponentInChildren<PlayerAuraFollow>(true);

        _playerRigidbody.gravityScale = 0f;
        _playerRigidbody.constraints = RigidbodyConstraints2D.FreezeRotation;
        _playerMovement.SetMovementEnabled(false);

        if (_playerAppearance == null)
        {
            Debug.LogError(
                "PlayerEntranceController: PlayerAppearance could not be found under the player.",
                this
            );

            return;
        }

        _appearanceOriginalPosition = _playerAppearance.localPosition;
        _appearanceOriginalRotation = _playerAppearance.localRotation;
        _appearanceOriginalScale = _playerAppearance.localScale;

        if (_playerAuraFollow != null)
        {
            _shouldEnableAuraFollow = _playerAuraFollow.enabled;
        }
    }

    /// <summary>
    /// Finds the existing PlayerAppearance child, allowing for trailing whitespace
    /// in its GameObject name.
    /// </summary>
    private Transform FindPlayerAppearance()
    {
        Transform[] _childTransforms = transform.GetComponentsInChildren<Transform>(true);

        for (int _i = 0; _i < _childTransforms.Length; _i++)
        {
            Transform _child = _childTransforms[_i];

            if (_child != transform && _child.name.Trim() == "PlayerAppearance")
            {
                return _child;
            }
        }

        return null;
    }

    #endregion

    #region Entrance

    /// <summary>
    /// Indicates whether the complete entrance sequence has finished.
    /// </summary>
    public bool IsEntranceComplete
    {
        get { return _isEntranceComplete; }
    }

    /// <summary>
    /// Keeps the player at the target grid position and starts the appearance entrance.
    /// </summary>
    /// <param name="_targetPosition">The final position where the player should land.</param>
    /// <param name="_landingWaveAnimation">The landing wave animation to play after arrival.</param>
    public void PlayEntrance(
        Vector3 _targetPosition,
        LandingWaveAnimation _landingWaveAnimation)
    {
        if (_entranceSettings == null)
        {
            Debug.LogError(
                "PlayerEntranceController: Entrance settings are missing!",
                this
            );

            return;
        }

        if (_playerAppearance == null)
        {
            Debug.LogError(
                "PlayerEntranceController: PlayerAppearance is missing!",
                this
            );

            return;
        }

        float _depthDirection;

        if (!TryGetDepthDirection(out _depthDirection))
        {
            return;
        }

        if (_entranceCoroutine != null)
        {
            StopCoroutine(_entranceCoroutine);
            _entranceCoroutine = null;
        }

        _entranceSequenceId++;
        _isLandingWaveComplete = false;
        _isEntranceComplete = false;

        _playerRigidbody.position = new Vector2(
            _targetPosition.x,
            _targetPosition.y
        );
        _playerRigidbody.linearVelocity = Vector2.zero;
        _playerMovement.SetMovementEnabled(false);

        RestoreAppearanceTransform();
        if (_playerAuraFollow != null)
        {
            _playerAuraFollow.enabled = false;
        }

        _appearanceEntrancePosition = _appearanceOriginalPosition;
        _appearanceEntrancePosition.z += _depthOffset * _depthDirection;

        _playerAppearance.localPosition = _appearanceEntrancePosition;
        _appearanceEntranceRotation =
            _appearanceOriginalRotation *
            Quaternion.Euler(0f, 0f, _initialRotationDegrees);
        _playerAppearance.localRotation = _appearanceEntranceRotation;
        _playerAppearance.localScale = Vector3.Scale(
            _appearanceOriginalScale,
            Vector3.one * _initialScaleMultiplier
        );

        _entranceCoroutine = StartCoroutine(
            AnimateEntrance(_landingWaveAnimation, _entranceSequenceId)
        );
    }

    /// <summary>
    /// Animates the appearance emerging in depth, then waits for the landing
    /// wave callback before ending the sequence.
    /// </summary>
    /// <param name="_landingWaveAnimation">The landing wave animation to play after emergence.</param>
    /// <param name="_sequenceId">Identifier used to ignore callbacks from an older entrance.</param>
    private IEnumerator AnimateEntrance(
        LandingWaveAnimation _landingWaveAnimation,
        int _sequenceId)
    {
        float _elapsedTime = 0f;
        float _duration = Mathf.Max(
            _entranceSettings.EntranceDuration,
            Time.fixedDeltaTime
        );

        while (_elapsedTime < _duration)
        {
            _elapsedTime += Time.fixedDeltaTime;

            float _progress = Mathf.Clamp01(_elapsedTime / _duration);
            AnimateAppearance(_progress, _elapsedTime);

            yield return new WaitForFixedUpdate();
        }

        RestoreAppearanceTransform();
        RestoreAuraFollow();

        if (_landingWaveAnimation != null)
        {
            int _callbackSequenceId = _sequenceId;
            _landingWaveAnimation.Play(
                delegate
                {
                    OnLandingWaveFinished(_callbackSequenceId);
                }
            );
        }
        else
        {
            OnLandingWaveFinished(_sequenceId);
        }

        while (_sequenceId == _entranceSequenceId && !_isLandingWaveComplete)
        {
            yield return null;
        }

        if (_sequenceId == _entranceSequenceId)
        {
            _entranceCoroutine = null;
        }
    }

    /// <summary>
    /// Applies depth movement, eased scale growth, and rotation to the appearance.
    /// </summary>
    /// <param name="_progress">Normalized entrance progress.</param>
    /// <param name="_elapsedTime">Elapsed entrance time in seconds.</param>
    private void AnimateAppearance(float _progress, float _elapsedTime)
    {
        Vector3 _appearancePosition = _appearanceOriginalPosition;
        _appearancePosition.z = Mathf.Lerp(
            _appearanceEntrancePosition.z,
            _appearanceOriginalPosition.z,
            Mathf.SmoothStep(0f, 1f, _progress)
        );
        _playerAppearance.localPosition = _appearancePosition;

        float _growth = Mathf.SmoothStep(
            _initialScaleMultiplier,
            1f,
            _progress
        );

        Vector3 _growthScale = _appearanceOriginalScale * _growth;
        Vector3 _landingScale = GetLandingScaleMultiplier(_progress);
        _playerAppearance.localScale = Vector3.Scale(_growthScale, _landingScale);

        float _safeRotationDuration = Mathf.Max(
            _rotationDuration,
            Time.fixedDeltaTime
        );
        float _rotationProgress = Mathf.Clamp01(_elapsedTime / _safeRotationDuration);
        float _smoothRotationProgress = Mathf.SmoothStep(0f, 1f, _rotationProgress);

        _playerAppearance.localRotation = Quaternion.Slerp(
            _appearanceEntranceRotation,
            _appearanceOriginalRotation,
            _smoothRotationProgress
        );
    }

    /// <summary>
    /// Determines which local Z direction moves PlayerAppearance away from
    /// the active camera.
    /// </summary>
    /// <param name="_depthDirection">Positive or negative local Z direction.</param>
    /// <returns>True when a usable camera-relative depth direction was found.</returns>
    private bool TryGetDepthDirection(out float _depthDirection)
    {
        _depthDirection = 0f;

        Camera _mainCamera = Camera.main;

        if (_mainCamera == null)
        {
            Debug.LogError(
                "PlayerEntranceController: Main Camera could not be found.",
                this
            );

            return false;
        }

        Transform _appearanceParent = _playerAppearance.parent;
        Vector3 _localDepthAxis = Vector3.forward;

        if (_appearanceParent != null)
        {
            _localDepthAxis = _appearanceParent
                .TransformDirection(Vector3.forward)
                .normalized;
        }

        float _cameraSide = Vector3.Dot(
            _mainCamera.transform.forward,
            _localDepthAxis
        );

        if (Mathf.Abs(_cameraSide) < 0.001f)
        {
            Vector3 _cameraToAppearance =
                _playerAppearance.position - _mainCamera.transform.position;
            _cameraSide = Vector3.Dot(_cameraToAppearance, _localDepthAxis);
        }

        if (Mathf.Abs(_cameraSide) < 0.001f)
        {
            Debug.LogError(
                "PlayerEntranceController: Camera orientation does not define a usable local Z depth direction.",
                this
            );

            return false;
        }

        if (_cameraSide > 0f)
        {
            _depthDirection = 1f;
        }
        else
        {
            _depthDirection = -1f;
        }

        return true;
    }

    /// <summary>
    /// Returns a subtle stretch, squash, and rebound multiplier for the final
    /// portion of the entrance.
    /// </summary>
    /// <param name="_progress">Normalized entrance progress.</param>
    private Vector3 GetLandingScaleMultiplier(float _progress)
    {
        const float _landingStartProgress = 0.72f;
        const float _segmentLength = 0.25f;

        Vector3 _neutralScale = Vector3.one;
        Vector3 _stretchScale = new Vector3(
            1f - _stretchIntensity * 0.35f,
            1f + _stretchIntensity,
            1f
        );
        Vector3 _squashScale = new Vector3(
            1f + _squashIntensity,
            1f - _squashIntensity * 0.5f,
            1f
        );
        Vector3 _bounceScale = new Vector3(
            1f - _bounceIntensity * 0.5f,
            1f + _bounceIntensity,
            1f
        );

        float _landingProgress = Mathf.Clamp01(
            (_progress - _landingStartProgress) / (1f - _landingStartProgress)
        );

        if (_landingProgress < _segmentLength)
        {
            float _segmentProgress = Mathf.SmoothStep(
                0f,
                1f,
                _landingProgress / _segmentLength
            );

            return Vector3.Lerp(_neutralScale, _stretchScale, _segmentProgress);
        }

        if (_landingProgress < _segmentLength * 2f)
        {
            float _segmentProgress = Mathf.SmoothStep(
                0f,
                1f,
                (_landingProgress - _segmentLength) / _segmentLength
            );

            return Vector3.Lerp(_stretchScale, _squashScale, _segmentProgress);
        }

        if (_landingProgress < _segmentLength * 3f)
        {
            float _segmentProgress = Mathf.SmoothStep(
                0f,
                1f,
                (_landingProgress - _segmentLength * 2f) / _segmentLength
            );

            return Vector3.Lerp(_squashScale, _bounceScale, _segmentProgress);
        }

        float _settleProgress = Mathf.SmoothStep(
            0f,
            1f,
            (_landingProgress - _segmentLength * 3f) / _segmentLength
        );

        return Vector3.Lerp(_bounceScale, _neutralScale, _settleProgress);
    }

    #endregion

    #region Completion

    /// <summary>
    /// Restores the appearance's exact cached local transform values.
    /// </summary>
    private void RestoreAppearanceTransform()
    {
        _playerAppearance.localPosition = _appearanceOriginalPosition;
        _playerAppearance.localRotation = _appearanceOriginalRotation;
        _playerAppearance.localScale = _appearanceOriginalScale;
    }

    /// <summary>
    /// Restores PlayerAuraFollow to the state it had before the entrance.
    /// </summary>
    private void RestoreAuraFollow()
    {
        if (_playerAuraFollow != null)
        {
            _playerAuraFollow.enabled = _shouldEnableAuraFollow;
        }
    }

    /// <summary>
    /// Completes the entrance only when the callback belongs to the active sequence.
    /// </summary>
    /// <param name="_sequenceId">Sequence identifier captured when the wave was started.</param>
    private void OnLandingWaveFinished(int _sequenceId)
    {
        if (_sequenceId != _entranceSequenceId)
        {
            return;
        }

        _playerMovement.SetMovementEnabled(true);
        _isLandingWaveComplete = true;
        _isEntranceComplete = true;

        Debug.Log("Player entrance completed!", this);
    }

    #endregion
}
