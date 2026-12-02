using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Analyzes paths and side branches in a generated maze and draws
/// the resulting route information in the Scene view.
/// </summary>
public class MazePathAnalyzer : MonoBehaviour
{
    #region Analysis Settings

    [Header("Analysis Settings")]

    [Tooltip("Maximum number of cells to include along each side branch.")]
    [Min(1)]
    [SerializeField] private int _maximumBranchDistance = 3;

    #endregion

    #region Analysis State

    private static readonly Vector2Int[] Directions =
    {
        Vector2Int.up,
        Vector2Int.right,
        Vector2Int.down,
        Vector2Int.left
    };

    private MazeGenerator _mazeGenerator;
    private GridManager _gridManager;
    private List<Vector2Int> _solutionPath = new List<Vector2Int>();
    private List<Vector2Int> _branchCells = new List<Vector2Int>();
    private Dictionary<Vector2Int, int> _branchDistances =
        new Dictionary<Vector2Int, int>();
    private HashSet<Vector2Int> _solutionPathCells =
        new HashSet<Vector2Int>();

    #endregion

    #region Analysis Results

    /// <summary>
    /// Gets the shortest path cells from the most recent analysis.
    /// </summary>
    public IReadOnlyList<Vector2Int> SolutionPath
    {
        get { return _solutionPath; }
    }

    /// <summary>
    /// Gets the distance from each analyzed branch cell to the solution path.
    /// </summary>
    public IReadOnlyDictionary<Vector2Int, int> BranchDistances
    {
        get { return _branchDistances; }
    }

    #endregion

    #region Solution Path

    /// <summary>
    /// Clears cached analysis before a new maze is generated.
    /// </summary>
    public void ResetAnalysis()
    {
        _solutionPath.Clear();
        ResetBranchAnalysis();
    }

    /// <summary>
    /// Finds the path connecting the starting cell to the goal cell
    /// using breadth-first search.
    /// </summary>
    public List<Vector2Int> GetSolutionPath(
        Vector2Int _startCell,
        Vector2Int _goalCell)
    {
        ResetAnalysis();

        if (!TryGetDependencies())
        {
            Debug.LogError(
                "MazePathAnalyzer: MazeGenerator or GridManager is missing.",
                this
            );

            return new List<Vector2Int>();
        }

        if (!_mazeGenerator.IsGenerated)
        {
            Debug.LogError(
                "MazePathAnalyzer: Cannot analyze a maze before it is generated.",
                this
            );

            return new List<Vector2Int>();
        }

        if (!_gridManager.IsInitialized)
        {
            Debug.LogError(
                "MazePathAnalyzer: GridManager has not been initialized.",
                this
            );

            return new List<Vector2Int>();
        }

        if (!_gridManager.IsInsideGrid(_startCell) ||
            !_gridManager.IsInsideGrid(_goalCell))
        {
            Debug.LogError(
                "MazePathAnalyzer: Start or goal position is outside the grid.",
                this
            );

            return new List<Vector2Int>();
        }

        bool[,] _visited = new bool[
            _gridManager.Width,
            _gridManager.Height
        ];
        Dictionary<Vector2Int, Vector2Int> _previousCells =
            new Dictionary<Vector2Int, Vector2Int>();
        Queue<Vector2Int> _cellsToVisit = new Queue<Vector2Int>();

        _cellsToVisit.Enqueue(_startCell);
        _visited[_startCell.x, _startCell.y] = true;

        bool _pathFound = false;

        while (_cellsToVisit.Count > 0)
        {
            Vector2Int _currentCell = _cellsToVisit.Dequeue();

            if (_currentCell == _goalCell)
            {
                _pathFound = true;
                break;
            }

            foreach (Vector2Int _direction in Directions)
            {
                if (!_mazeGenerator.CanMove(_currentCell, _direction))
                {
                    continue;
                }

                Vector2Int _nextCell = _currentCell + _direction;

                if (_visited[_nextCell.x, _nextCell.y])
                {
                    continue;
                }

                _visited[_nextCell.x, _nextCell.y] = true;
                _previousCells.Add(_nextCell, _currentCell);
                _cellsToVisit.Enqueue(_nextCell);
            }
        }

        if (!_pathFound)
        {
            Debug.LogWarning(
                "MazePathAnalyzer: No valid path was found to the goal.",
                this
            );

            return new List<Vector2Int>();
        }

        Vector2Int _pathCell = _goalCell;
        _solutionPath.Add(_pathCell);

        while (_pathCell != _startCell)
        {
            _pathCell = _previousCells[_pathCell];
            _solutionPath.Add(_pathCell);
        }

        _solutionPath.Reverse();
        GetNearbyBranchCells(_solutionPath, _maximumBranchDistance);

        Debug.Log(
            "Maze solution path found. Total cells: " + _solutionPath.Count,
            this
        );

        return new List<Vector2Int>(_solutionPath);
    }

    #endregion

    #region Path Candidates and Directions

    /// <summary>
    /// Gets cells in the interior of straight sections of the solution path.
    /// </summary>
    public List<Vector2Int> GetStraightPathCandidates()
    {
        List<Vector2Int> _candidates = new List<Vector2Int>();

        foreach (Vector2Int _cell in _solutionPath)
        {
            if (TryGetStraightPathDirection(_cell, out _))
            {
                _candidates.Add(_cell);
            }
        }

        return _candidates;
    }

    /// <summary>
    /// Gets the branch cells found during the most recent path analysis.
    /// </summary>
    public List<Vector2Int> GetSideBranchCandidates()
    {
        return new List<Vector2Int>(_branchCells);
    }

    /// <summary>
    /// Gets the direction of travel through a straight section of the
    /// solution path. Returns false for turns, start, and goal cells.
    /// </summary>
    public bool TryGetStraightPathDirection(
        Vector2Int _cell,
        out Vector2Int _direction)
    {
        _direction = Vector2Int.zero;

        int _index = _solutionPath.IndexOf(_cell);

        if (_index <= 0 || _index >= _solutionPath.Count - 1)
        {
            return false;
        }

        Vector2Int _previousCell = _solutionPath[_index - 1];
        Vector2Int _nextCell = _solutionPath[_index + 1];
        Vector2Int _incomingDirection = _cell - _previousCell;
        Vector2Int _outgoingDirection = _nextCell - _cell;

        if (_incomingDirection != _outgoingDirection)
        {
            return false;
        }

        _direction = _outgoingDirection;
        return true;
    }

    #endregion

    #region Branch Analysis

    /// <summary>
    /// Finds the direction from a branch cell toward the main solution path.
    /// </summary>
    public bool TryGetBranchDirectionToSolution(
        Vector2Int _cell,
        out Vector2Int _direction)
    {
        _direction = Vector2Int.zero;

        if (!TryGetDependencies() ||
            !_branchDistances.TryGetValue(_cell, out int _currentDistance))
        {
            return false;
        }

        foreach (Vector2Int _candidateDirection in Directions)
        {
            if (!_mazeGenerator.CanMove(_cell, _candidateDirection))
            {
                continue;
            }

            Vector2Int _neighbor = _cell + _candidateDirection;

            if (_solutionPathCells.Contains(_neighbor))
            {
                _direction = _candidateDirection;
                return true;
            }

            if (_branchDistances.TryGetValue(
                _neighbor,
                out int _neighborDistance) &&
                _neighborDistance < _currentDistance)
            {
                _direction = _candidateDirection;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Finds cells within a specified distance from the solution path.
    /// Cells belonging to the solution path are excluded.
    /// </summary>
    public List<Vector2Int> GetNearbyBranchCells(
        List<Vector2Int> _path,
        int _maxDistance)
    {
        ResetBranchAnalysis();

        if (!TryGetDependencies() ||
            !_mazeGenerator.IsGenerated ||
            _path == null ||
            _path.Count == 0 ||
            _maxDistance < 1)
        {
            return new List<Vector2Int>();
        }

        _solutionPath = new List<Vector2Int>(_path);
        _solutionPathCells.UnionWith(_path);

        Queue<Vector2Int> _cellsToVisit = new Queue<Vector2Int>();

        foreach (Vector2Int _pathCell in _path)
        {
            foreach (Vector2Int _direction in Directions)
            {
                if (!_mazeGenerator.CanMove(_pathCell, _direction))
                {
                    continue;
                }

                Vector2Int _neighbor = _pathCell + _direction;

                if (_solutionPathCells.Contains(_neighbor) ||
                    _branchDistances.ContainsKey(_neighbor))
                {
                    continue;
                }

                _branchDistances.Add(_neighbor, 1);
                _branchCells.Add(_neighbor);
                _cellsToVisit.Enqueue(_neighbor);
            }
        }

        while (_cellsToVisit.Count > 0)
        {
            Vector2Int _currentCell = _cellsToVisit.Dequeue();
            int _currentDistance = _branchDistances[_currentCell];

            if (_currentDistance >= _maxDistance)
            {
                continue;
            }

            foreach (Vector2Int _direction in Directions)
            {
                if (!_mazeGenerator.CanMove(_currentCell, _direction))
                {
                    continue;
                }

                Vector2Int _neighbor = _currentCell + _direction;

                if (_solutionPathCells.Contains(_neighbor) ||
                    _branchDistances.ContainsKey(_neighbor))
                {
                    continue;
                }

                _branchDistances.Add(_neighbor, _currentDistance + 1);
                _branchCells.Add(_neighbor);
                _cellsToVisit.Enqueue(_neighbor);
            }
        }

        return new List<Vector2Int>(_branchCells);
    }

    /// <summary>
    /// Returns the distance of a branch cell from the solution path,
    /// or -1 when the cell is not part of an analyzed branch.
    /// </summary>
    public int GetBranchDistance(Vector2Int _cell)
    {
        return _branchDistances.TryGetValue(_cell, out int _distance)
            ? _distance
            : -1;
    }

    #endregion

    #region Internal Helpers

    private bool TryGetDependencies()
    {
        if (_mazeGenerator == null)
        {
            _mazeGenerator = GetComponent<MazeGenerator>();
        }

        if (_mazeGenerator == null)
        {
            return false;
        }

        _gridManager = _mazeGenerator.GridManager;
        return _gridManager != null;
    }

    private void ResetBranchAnalysis()
    {
        _branchCells.Clear();
        _branchDistances.Clear();
        _solutionPathCells.Clear();
    }

    #endregion

    #region Gizmos

    private void OnDrawGizmos()
    {
        if (!TryGetDependencies() ||
            !_gridManager.IsInitialized ||
            _solutionPath.Count == 0)
        {
            return;
        }

        for (int _i = 0; _i < _solutionPath.Count; _i++)
        {
            Vector2Int _cell = _solutionPath[_i];
            Vector2 _worldPosition = _gridManager.GridToWorld(_cell);
            Vector3 _position = new Vector3(
                _worldPosition.x,
                _worldPosition.y,
                -0.1f
            );

            if (_i == 0)
            {
                Gizmos.color = Color.green;
            }
            else if (_i == _solutionPath.Count - 1)
            {
                Gizmos.color = Color.red;
            }
            else
            {
                Vector2Int _incomingDirection =
                    _cell - _solutionPath[_i - 1];
                Vector2Int _outgoingDirection =
                    _solutionPath[_i + 1] - _cell;

                Gizmos.color = _incomingDirection == _outgoingDirection
                    ? Color.cyan
                    : new Color(1f, 0.5f, 0f);
            }

            Gizmos.DrawSphere(
                _position,
                _gridManager.CellSize * 0.12f
            );

            if (_i < _solutionPath.Count - 1)
            {
                Vector2 _nextWorldPosition =
                    _gridManager.GridToWorld(_solutionPath[_i + 1]);
                Gizmos.DrawLine(
                    _position,
                    new Vector3(
                        _nextWorldPosition.x,
                        _nextWorldPosition.y,
                        -0.1f
                    )
                );
            }
        }

        Gizmos.color = Color.magenta;
        float _markerSize = _gridManager.CellSize * 0.35f;

        foreach (Vector2Int _branchCell in _branchCells)
        {
            Vector2 _worldPosition = _gridManager.GridToWorld(_branchCell);
            Gizmos.DrawCube(
                new Vector3(_worldPosition.x, _worldPosition.y, -0.5f),
                new Vector3(_markerSize, _markerSize, 0.1f)
            );
        }
    }

    #endregion
}
