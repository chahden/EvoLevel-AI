
using System.Collections;
using UnityEngine;

/// <summary>
/// Creates the landing platform and player.
/// Coordinates the platform entrance before starting
/// the player's entrance sequence.
/// </summary>
public class PlayerSpawner : MonoBehaviour
{
    #region Inspector Fields

    [Header("References")]

    [Tooltip("Grid manager providing grid positions.")]
    [SerializeField] private GridManager _gridManager;

    [Tooltip("Prefab used to create the player.")]
    [SerializeField] private GameObject _playerPrefab;

    [Tooltip("Prefab used to create the landing platform.")]
    [SerializeField] private GameObject _landingPlatformPrefab;

    [Header("Sequence Settings")]

    [Tooltip("Delay between the platform entrance and player appearance.")]
    [Min(0f)]
    [SerializeField] private float _playerSpawnDelay = 0.35f;

    #endregion

    #region Private Variables

    private GameObject _playerInstance;
    private GameObject _landingPlatformInstance;

    private PlayerEntranceController _entranceController;
    private PlatformEntranceAnimation _platformEntranceAnimation;

    private Coroutine _spawnCoroutine;

    private bool _isSpawnFailed;

    #endregion

    #region Properties

    /// <summary>
    /// Indicates whether the player has been created.
    /// </summary>
    public bool IsPlayerSpawned
    {
        get { return _playerInstance != null; }
    }

    /// <summary>
    /// Indicates whether the player entrance is complete.
    /// </summary>
    public bool IsEntranceComplete
    {
        get
        {
            if (_entranceController == null)
            {
                return false;
            }

            return _entranceController.IsEntranceComplete;
        }
    }

    /// <summary>
    /// Indicates whether the spawning sequence has failed.
    /// </summary>
    public bool HasSpawnFailed
    {
        get { return _isSpawnFailed; }
    }

    #endregion

    #region Player Spawning

    /// <summary>
    /// Starts the platform and player spawning sequence.
    /// </summary>
    public void SpawnPlayer(Vector2Int _startCell)
    {
        if (_spawnCoroutine != null || _playerInstance != null)
        {
            Debug.LogWarning(
                "PlayerSpawner: A player spawning sequence is already active.",
                this
            );

            return;
        }

        _isSpawnFailed = false;

        if (!ValidateSpawnRequest(_startCell))
        {
            _isSpawnFailed = true;
            return;
        }

        Vector2 _startPosition =
            _gridManager.GridToWorld(_startCell);

        Vector3 _spawnPosition = new Vector3(
            _startPosition.x,
            _startPosition.y,
            transform.position.z
        );

        _spawnCoroutine = StartCoroutine(
            SpawnPlayerSequence(_spawnPosition)
        );
    }

    /// <summary>
    /// Executes the platform entrance followed by player creation.
    /// </summary>
    private IEnumerator SpawnPlayerSequence(Vector3 _spawnPosition)
    {
        // STEP 1: Create the landing platform.

        if (!CreateLandingPlatform(_spawnPosition))
        {
            _isSpawnFailed = true;
            _spawnCoroutine = null;
            yield break;
        }

        // STEP 2: Start the platform entrance animation.

        _platformEntranceAnimation.Play();

        // Wait until the platform finishes emerging.

        while (_platformEntranceAnimation != null &&
               !_platformEntranceAnimation.IsComplete)
        {
            yield return null;
        }

        if (_platformEntranceAnimation == null)
        {
            Debug.LogError(
                "PlayerSpawner: Platform entrance animation was interrupted.",
                this
            );

            _isSpawnFailed = true;
            _spawnCoroutine = null;
            yield break;
        }

        Debug.Log("Landing platform entrance completed.", this);

        // STEP 3: Wait before creating the player.

        yield return new WaitForSeconds(_playerSpawnDelay);

        // STEP 4: Create the player.

        _playerInstance = Instantiate(
            _playerPrefab,
            _spawnPosition,
            transform.rotation
        );

        _entranceController =
            _playerInstance.GetComponent<PlayerEntranceController>();

        if (_entranceController == null)
        {
            Debug.LogError(
                "PlayerSpawner: PlayerEntranceController is missing "
                + "from the player prefab!",
                _playerInstance
            );

            Destroy(_playerInstance);
            _playerInstance = null;

            _isSpawnFailed = true;
            _spawnCoroutine = null;
            yield break;
        }

        // STEP 5: Start the player's entrance animation.

        _entranceController.PlayEntrance(
            _spawnPosition,
            GetLandingWaveAnimation()
        );

        Debug.Log("Player created. Entrance animation started.", this);

        _spawnCoroutine = null;
    }

    /// <summary>
    /// Validates the references and starting position
    /// required by the spawning sequence.
    /// </summary>
    private bool ValidateSpawnRequest(Vector2Int _startCell)
    {
        if (_gridManager == null || !_gridManager.IsInitialized)
        {
            Debug.LogError(
                "PlayerSpawner: GridManager is missing or not initialized!",
                this
            );

            return false;
        }

        if (_playerPrefab == null)
        {
            Debug.LogError(
                "PlayerSpawner: Player prefab is missing!",
                this
            );

            return false;
        }

        if (_landingPlatformPrefab == null)
        {
            Debug.LogError(
                "PlayerSpawner: Landing platform prefab is missing!",
                this
            );

            return false;
        }

        if (!_gridManager.IsInsideGrid(_startCell))
        {
            Debug.LogError(
                "PlayerSpawner: Start cell is outside the grid!",
                this
            );

            return false;
        }

        return true;
    }

    /// <summary>
    /// Respawns the player after clearing the previous instance.
    /// </summary>
    public void RespawnPlayer(Vector2Int _startCell)
    {
        ClearPlayer();
        SpawnPlayer(_startCell);
    }

    /// <summary>
    /// Stops the current sequence and removes the player
    /// and landing platform instances.
    /// </summary>
    public void ClearPlayer()
    {
        if (_spawnCoroutine != null)
        {
            StopCoroutine(_spawnCoroutine);
            _spawnCoroutine = null;
        }

        if (_playerInstance != null)
        {
            Destroy(_playerInstance);
            _playerInstance = null;
        }

        if (_landingPlatformInstance != null)
        {
            Destroy(_landingPlatformInstance);
            _landingPlatformInstance = null;
        }

        _entranceController = null;
        _platformEntranceAnimation = null;

        _isSpawnFailed = false;
    }

    #endregion

    #region Landing Platform

    /// <summary>
    /// Creates the landing platform and retrieves
    /// its entrance and landing wave animations.
    /// </summary>
    private bool CreateLandingPlatform(Vector3 _position)
    {
        _landingPlatformInstance = Instantiate(
            _landingPlatformPrefab,
            _position,
            Quaternion.identity
        );

        _landingPlatformInstance.name = "LandingPlatform";
        _landingPlatformInstance.SetActive(true);

        _platformEntranceAnimation =
            _landingPlatformInstance
                .GetComponentInChildren<PlatformEntranceAnimation>(true);

        if (_platformEntranceAnimation == null)
        {
            Debug.LogError(
                "PlayerSpawner: PlatformEntranceAnimation is missing "
                + "from the landing platform prefab!",
                _landingPlatformInstance
            );

            Destroy(_landingPlatformInstance);
            _landingPlatformInstance = null;

            return false;
        }

        return true;
    }

    /// <summary>
    /// Retrieves the landing wave animation from the platform.
    /// </summary>
    private LandingWaveAnimation GetLandingWaveAnimation()
    {
        if (_landingPlatformInstance == null)
        {
            return null;
        }

        return _landingPlatformInstance
            .GetComponentInChildren<LandingWaveAnimation>(true);
    }

    #endregion
}
