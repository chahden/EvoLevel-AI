
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Generates obstacles using analyzed maze paths and side branches.
/// Controls obstacle placement, spacing, and orientation.
/// </summary>
public class ObstacleGenerator : MonoBehaviour
{
    #region Inspector Fields

    [Header("References")]

    [Tooltip("Grid manager providing grid dimensions and world positions.")]
    [SerializeField] private GridManager _gridManager;

    [Tooltip("Maze generator providing access to maze passages.")]
    [SerializeField] private MazeGenerator _mazeGenerator;

    [Tooltip("Prefab used to create spike obstacles.")]
    [SerializeField] private GameObject _spikePrefab;

    [Tooltip("Parent used to organize generated obstacles.")]
    [SerializeField] private Transform _obstacleParent;

    [Header("Main Path Hazards")]

    [Tooltip("Number of spikes to generate on the main solution path.")]
    [Min(0)]
    [SerializeField] private int _mainPathHazardCount = 8;

    [Tooltip("Minimum number of path cells to leave clear near the start and goal.")]
    [Min(0)]
    [SerializeField] private int _pathSafetyMargin = 2;

    [Header("Side Branch Hazards")]

    [Tooltip("Number of spikes to generate near the main solution path.")]
    [Min(0)]
    [SerializeField] private int _sideBranchHazardCount = 4;

    [Tooltip("Maximum branch distance from the main solution path.")]
    [Min(1)]
    [SerializeField] private int _maximumBranchPlacementDistance = 2;

    [Header("Placement Settings")]

    [Tooltip("Minimum Manhattan distance between generated spike cells.")]
    [Min(0)]
    [SerializeField] private int _minimumCellSpacing = 3;

    [Header("Visual Orientation")]

    [Tooltip("Log each spike's direction and resulting visual orientation in Editor and Development builds.")]
    [SerializeField] private bool _logSpikeRotations = true;

    #endregion

    #region Private Variables

    private static readonly Vector2Int[] CardinalDirections =
    {
        Vector2Int.up,
        Vector2Int.right,
        Vector2Int.down,
        Vector2Int.left
    };

    private MazePathAnalyzer _mazePathAnalyzer;

    #endregion

    #region Generation

    /// <summary>
    /// Generates main-path and side-branch hazards
    /// using the results provided by MazePathAnalyzer.
    /// </summary>
    public bool GenerateObstacles(LevelConfiguration _configuration)
    {
        if (!ValidateReferences(_configuration))
        {
            return false;
        }

        PrepareObstacleParent();
        ClearExistingObstacles();

        // Retrieve cells suitable for main-path hazards.
        List<Vector2Int> _mainPathCandidates =
            GetMainPathCandidates();

        // Retrieve cells suitable for side-branch hazards.
        List<Vector2Int> _sideBranchCandidates =
            GetSideBranchCandidates();

        // Keep track of all occupied obstacle cells.
        List<Vector2Int> _selectedCells =
            new List<Vector2Int>();

        // Generate hazards along the actual solution path first.
        int _mainPathSpawned = SpawnFromCandidates(
            _mainPathCandidates,
            _mainPathHazardCount,
            true,
            _selectedCells,
            1
        );

        // Generate misleading hazards near the solution path.
        int _sideBranchSpawned = SpawnFromCandidates(
            _sideBranchCandidates,
            _sideBranchHazardCount,
            false,
            _selectedCells,
            _mainPathSpawned + 1
        );

        int _totalSpawned = _mainPathSpawned + _sideBranchSpawned;

        Debug.Log(
            "Obstacle generation completed | Main path: "
            + _mainPathSpawned
            + "/" + _mainPathHazardCount
            + " | Side branches: "
            + _sideBranchSpawned
            + "/" + _sideBranchHazardCount
            + " | Total: " + _totalSpawned,
            this
        );

        if (_totalSpawned == 0)
        {
            Debug.LogWarning(
                "ObstacleGenerator: No valid obstacle positions were found.",
                this
            );
        }

        return true;
    }

    #endregion

    #region Candidate Selection

    /// <summary>
    /// Retrieves straight solution-path cells while
    /// preserving the safety margin around the start and goal.
    /// </summary>
    private List<Vector2Int> GetMainPathCandidates()
    {
        List<Vector2Int> _candidates = new List<Vector2Int>();

        List<Vector2Int> _straightCells =
            _mazePathAnalyzer.GetStraightPathCandidates();

        IReadOnlyList<Vector2Int> _solutionPath =
            _mazePathAnalyzer.SolutionPath;

        foreach (Vector2Int _cell in _straightCells)
        {
            int _pathIndex = FindPathIndex(_solutionPath, _cell);

            if (_pathIndex < _pathSafetyMargin ||
                _pathIndex >= _solutionPath.Count - _pathSafetyMargin)
            {
                continue;
            }

            _candidates.Add(_cell);
        }

        return _candidates;
    }

    /// <summary>
    /// Retrieves nearby branch cells while excluding
    /// distant cells and dead ends.
    /// </summary>
    private List<Vector2Int> GetSideBranchCandidates()
    {
        List<Vector2Int> _candidates = new List<Vector2Int>();

        List<Vector2Int> _branchCells =
            _mazePathAnalyzer.GetSideBranchCandidates();

        foreach (Vector2Int _cell in _branchCells)
        {
            int _branchDistance =
                _mazePathAnalyzer.GetBranchDistance(_cell);

            if (_branchDistance < 1 ||
                _branchDistance > _maximumBranchPlacementDistance)
            {
                continue;
            }

            // Avoid simple dead ends.
            if (GetOpenPassageCount(_cell) < 2)
            {
                continue;
            }

            // Ensure a direction toward the main path exists.
            if (!_mazePathAnalyzer.TryGetBranchDirectionToSolution(
                _cell,
                out Vector2Int _direction))
            {
                continue;
            }

            _candidates.Add(_cell);
        }

        return _candidates;
    }

    /// <summary>
    /// Finds the index of a cell in the ordered solution path.
    /// Returns -1 when the cell does not belong to the path.
    /// </summary>
    private int FindPathIndex(
        IReadOnlyList<Vector2Int> _path,
        Vector2Int _targetCell)
    {
        for (int _i = 0; _i < _path.Count; _i++)
        {
            if (_path[_i] == _targetCell)
            {
                return _i;
            }
        }

        return -1;
    }

    #endregion

    #region Obstacle Spawning

    /// <summary>
    /// Selects candidates, checks their spacing,
    /// calculates their orientation, and spawns the spikes.
    /// </summary>
    private int SpawnFromCandidates(
        List<Vector2Int> _candidates,
        int _requestedCount,
        bool _isMainPath,
        List<Vector2Int> _selectedCells,
        int _firstObstacleIndex)
    {
        if (_requestedCount <= 0 || _candidates.Count == 0)
        {
            return 0;
        }

        ShuffleCandidates(_candidates);

        int _spawnedCount = 0;

        foreach (Vector2Int _cell in _candidates)
        {
            if (_spawnedCount >= _requestedCount)
            {
                break;
            }

            if (!HasRequiredSpacing(_cell, _selectedCells))
            {
                continue;
            }

            Vector2Int _direction;
            bool _hasDirection;

            if (_isMainPath)
            {
                _hasDirection =
                    _mazePathAnalyzer.TryGetStraightPathDirection(
                        _cell,
                        out _direction
                    );
            }
            else
            {
                _hasDirection =
                    _mazePathAnalyzer.TryGetBranchDirectionToSolution(
                        _cell,
                        out _direction
                    );
            }

            if (!_hasDirection)
            {
                continue;
            }

            int _obstacleNumber =
                _firstObstacleIndex + _spawnedCount;

            if (!SpawnSpike(
                _cell,
                _direction,
                _obstacleNumber,
                _isMainPath))
            {
                continue;
            }

            _selectedCells.Add(_cell);
            _spawnedCount++;
        }

        return _spawnedCount;
    }

    /// <summary>
    /// Creates a spike at the centre of the selected grid cell.
    /// Only the visual child receives the calculated rotation.
    /// </summary>
    private bool SpawnSpike(
        Vector2Int _cell,
        Vector2Int _gridDirection,
        int _obstacleNumber,
        bool _isMainPath)
    {
        if (!TryGetWorldDirection(
            _cell,
            _gridDirection,
            out Vector2 _worldDirection))
        {
            return false;
        }

        Vector2 _worldPosition = _gridManager.GridToWorld(_cell);

        GameObject _obstacle = Instantiate(
            _spikePrefab,
            new Vector3(_worldPosition.x, _worldPosition.y, 0f),
            Quaternion.identity,
            _obstacleParent
        );

        SpikeAnimation _spikeAnimation =
            _obstacle.GetComponentInChildren<SpikeAnimation>(true);

        if (_spikeAnimation == null)
        {
            Debug.LogError(
                "ObstacleGenerator: SpikeAnimation is missing "
                + "from the spike prefab!",
                _obstacle
            );

            Destroy(_obstacle);
            return false;
        }

        Vector2 _tipDirection;

        if (_isMainPath)
        {
            _tipDirection = -_worldDirection;
        }
        else
        {
            _tipDirection = _worldDirection;
        }

        float _rotation = GetRotationForWorldDirection(_tipDirection);
        Transform _visualTransform = _spikeAnimation.transform;
        _visualTransform.rotation = Quaternion.Euler(
            0f,
            0f,
            _rotation
        );

        if (_isMainPath)
        {
            _obstacle.name = "MainPathSpike_" + _obstacleNumber;
        }
        else
        {
            _obstacle.name = "BranchSpike_" + _obstacleNumber;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (_logSpikeRotations)
        {
            Vector3 _actualTipDirection =
                _visualTransform.TransformDirection(Vector3.up).normalized;
            string _obstacleType;

            if (_isMainPath)
            {
                _obstacleType = "Main path";
            }
            else
            {
                _obstacleType = "Side branch";
            }

            Debug.Log(
                "Spike orientation | Type: " + _obstacleType
                + " | Cell: " + _cell
                + " | Grid direction: " + _gridDirection
                + " | Selected passage direction: "
                + _worldDirection.ToString("F3")
                + " | Expected tip direction: "
                + _tipDirection.ToString("F3")
                + " | Angle: " + _rotation.ToString("F1")
                + " degrees"
                + " | Visual world rotation: "
                + _visualTransform.eulerAngles.ToString("F1")
                + " | Actual visual tip direction: "
                + new Vector2(
                    _actualTipDirection.x,
                    _actualTipDirection.y
                ).ToString("F3"),
                _visualTransform
            );
        }
#endif

        return true;
    }

    #endregion

    #region Direction Detection

    /// <summary>
    /// Converts a valid open grid passage into its corresponding world direction.
    /// </summary>
    private bool TryGetWorldDirection(
        Vector2Int _cell,
        Vector2Int _gridDirection,
        out Vector2 _worldDirection)
    {
        _worldDirection = Vector2.zero;

        if (!_mazeGenerator.CanMove(_cell, _gridDirection))
        {
            Debug.LogError(
                "ObstacleGenerator: Cannot orient a spike along a closed "
                + "or invalid maze passage. Cell: " + _cell
                + " | Direction: " + _gridDirection,
                this
            );

            return false;
        }

        Vector2 _cellWorldPosition = _gridManager.GridToWorld(_cell);
        Vector2 _nextCellWorldPosition =
            _gridManager.GridToWorld(_cell + _gridDirection);
        Vector2 _worldOffset =
            _nextCellWorldPosition - _cellWorldPosition;

        if (_worldOffset.sqrMagnitude <= Mathf.Epsilon)
        {
            Debug.LogError(
                "ObstacleGenerator: Grid cells map to the same world position "
                + "and cannot provide a spike direction. Cell: " + _cell,
                this
            );

            return false;
        }

        _worldDirection = _worldOffset.normalized;
        return true;
    }

    /// <summary>
    /// Calculates the Z rotation that points a local positive-Y tip
    /// toward the requested world-space direction.
    /// </summary>
    private float GetRotationForWorldDirection(Vector2 _worldDirection)
    {
        float _signedAngle = Vector2.SignedAngle(
            Vector2.up,
            _worldDirection
        );

        return Mathf.Repeat(_signedAngle, 360f);
    }

    /// <summary>
    /// Counts the open passages connected to a specified cell.
    /// </summary>
    private int GetOpenPassageCount(Vector2Int _cell)
    {
        int _passageCount = 0;

        foreach (Vector2Int _direction in CardinalDirections)
        {
            if (_mazeGenerator.CanMove(_cell, _direction))
            {
                _passageCount++;
            }
        }

        return _passageCount;
    }

    #endregion

    #region Placement Validation

    /// <summary>
    /// Checks whether a candidate cell has enough distance
    /// from all previously selected obstacle cells.
    /// </summary>
    private bool HasRequiredSpacing(
        Vector2Int _cell,
        List<Vector2Int> _selectedCells)
    {
        foreach (Vector2Int _selectedCell in _selectedCells)
        {
            int _distance =
                Mathf.Abs(_cell.x - _selectedCell.x) +
                Mathf.Abs(_cell.y - _selectedCell.y);

            if (_distance < _minimumCellSpacing)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Randomizes candidate order so obstacle placement
    /// changes between generated levels.
    /// </summary>
    private void ShuffleCandidates(List<Vector2Int> _candidates)
    {
        for (int _i = _candidates.Count - 1; _i > 0; _i--)
        {
            int _randomIndex = Random.Range(0, _i + 1);

            Vector2Int _temporary = _candidates[_i];

            _candidates[_i] = _candidates[_randomIndex];
            _candidates[_randomIndex] = _temporary;
        }
    }

    #endregion

    #region Validation

    /// <summary>
    /// Checks whether all required references and analysis results exist.
    /// </summary>
    private bool ValidateReferences(LevelConfiguration _configuration)
    {
        if (_configuration == null)
        {
            Debug.LogError(
                "ObstacleGenerator: Level configuration is missing!",
                this
            );

            return false;
        }

        if (_gridManager == null || !_gridManager.IsInitialized)
        {
            Debug.LogError(
                "ObstacleGenerator: GridManager is missing or not initialized!",
                this
            );

            return false;
        }

        if (_mazeGenerator == null || !_mazeGenerator.IsGenerated)
        {
            Debug.LogError(
                "ObstacleGenerator: MazeGenerator is missing or maze "
                + "has not been generated!",
                this
            );

            return false;
        }

        if (_mazeGenerator.GridManager != _gridManager)
        {
            Debug.LogError(
                "ObstacleGenerator: GridManager reference does not match "
                + "the MazeGenerator reference!",
                this
            );

            return false;
        }

        _mazePathAnalyzer =
            _mazeGenerator.GetComponent<MazePathAnalyzer>();

        if (_mazePathAnalyzer == null ||
            _mazePathAnalyzer.SolutionPath.Count == 0)
        {
            Debug.LogError(
                "ObstacleGenerator: MazePathAnalyzer is missing "
                + "or has no valid solution path!",
                this
            );

            return false;
        }

        if (_spikePrefab == null)
        {
            Debug.LogError(
                "ObstacleGenerator: Spike prefab is missing!",
                this
            );

            return false;
        }

        if (_spikePrefab.GetComponentInChildren<SpikeAnimation>(true) == null)
        {
            Debug.LogError(
                "ObstacleGenerator: SpikeAnimation is missing "
                + "from the spike prefab!",
                this
            );

            return false;
        }

        return true;
    }

    #endregion

    #region Obstacle Organization

    /// <summary>
    /// Creates a parent object when no obstacle parent is assigned.
    /// </summary>
    private void PrepareObstacleParent()
    {
        if (_obstacleParent == null)
        {
            GameObject _parent = new GameObject("GeneratedObstacles");

            _obstacleParent = _parent.transform;
        }
    }

    /// <summary>
    /// Removes obstacles generated during a previous generation.
    /// </summary>
    private void ClearExistingObstacles()
    {
        for (int _i = _obstacleParent.childCount - 1; _i >= 0; _i--)
        {
            Destroy(_obstacleParent.GetChild(_i).gameObject);
        }
    }

    #endregion
}
