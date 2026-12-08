
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Coordinates the main level preparation sequence.
/// Controls level initialization, maze generation,
/// path analysis, player entrance, goal spawning,
/// and obstacle generation.
/// </summary>
public class GameFlowManager : MonoBehaviour
{
    #region Inspector Fields

    [Header("References")]

    [Tooltip("Generates and initializes the current level configuration.")]
    [SerializeField] private LevelGenerator _levelGenerator;

    [Tooltip("Generates the maze and controls its reveal animation.")]
    [SerializeField] private MazeGenerator _mazeGenerator;

    [Tooltip("Creates the player and manages the player's entrance sequence.")]
    [SerializeField] private PlayerSpawner _playerSpawner;

    [Tooltip("Creates the goal at the configured goal cell.")]
    [SerializeField] private GoalSpawner _goalSpawner;

    [Tooltip("Generates obstacles inside the maze.")]
    [SerializeField] private ObstacleGenerator _obstacleGenerator;

    #endregion

    #region Private Variables

    // Prevents multiple game flow sequences from running simultaneously.
    private Coroutine _gameFlowCoroutine;

    #endregion

    #region Initialization

    /// <summary>
    /// Automatically starts the level preparation sequence
    /// when the scene begins.
    /// </summary>
    private void Start()
    {
        StartGameFlow();
    }

    #endregion

    #region Game Flow

    /// <summary>
    /// Starts the game flow coroutine if another sequence
    /// is not already running.
    /// </summary>
    public void StartGameFlow()
    {
        if (_gameFlowCoroutine != null)
        {
            Debug.LogWarning("Game flow is already running.", this);
            return;
        }

        _gameFlowCoroutine = StartCoroutine(RunGameFlow());
    }

    /// <summary>
    /// Executes the level preparation sequence in order.
    /// </summary>
    private IEnumerator RunGameFlow()
    {
        // STEP 1: Validate required references.

        if (_levelGenerator == null ||
            _mazeGenerator == null ||
            _playerSpawner == null ||
            _goalSpawner == null ||
            _obstacleGenerator == null)
        {
            Debug.LogError(
                "GameFlowManager: One or more references are missing!",
                this
            );

            _gameFlowCoroutine = null;
            yield break;
        }

        MazePathAnalyzer _mazePathAnalyzer =
            _mazeGenerator.GetComponent<MazePathAnalyzer>();

        if (_mazePathAnalyzer == null)
        {
            Debug.LogError(
                "GameFlowManager: MazePathAnalyzer is missing from MazeGenerator.",
                this
            );

            _gameFlowCoroutine = null;
            yield break;
        }

        // STEP 2: Initialize the level configuration.

        _levelGenerator.InitializeLevel();

        LevelConfiguration _configuration =
            _levelGenerator.CurrentConfiguration;

        if (_configuration == null)
        {
            Debug.LogError(
                "GameFlowManager: Level configuration is invalid.",
                this
            );

            _gameFlowCoroutine = null;
            yield break;
        }

        // STEP 3: Generate the maze.

        _mazeGenerator.GenerateMaze();

        if (!_mazeGenerator.IsGenerated)
        {
            Debug.LogError(
                "GameFlowManager: Maze generation failed.",
                this
            );

            _gameFlowCoroutine = null;
            yield break;
        }

        // STEP 4: Analyze the generated maze.

        List<Vector2Int> _solutionPath =
            _mazePathAnalyzer.GetSolutionPath(
                _configuration.StartCell,
                _configuration.GoalCell
            );

        if (_solutionPath.Count == 0)
        {
            Debug.LogError(
                "GameFlowManager: Solution path analysis failed.",
                this
            );

            _gameFlowCoroutine = null;
            yield break;
        }

        // Retrieve the analyzed obstacle candidates.

        List<Vector2Int> _straightCandidates =
            _mazePathAnalyzer.GetStraightPathCandidates();

        List<Vector2Int> _sideCandidates =
            _mazePathAnalyzer.GetSideBranchCandidates();

        Debug.Log(
            "Maze analysis completed | Path: "
            + _solutionPath.Count
            + " | Straight cells: "
            + _straightCandidates.Count
            + " | Branch cells: "
            + _sideCandidates.Count,
            this
        );

        // Wait until the maze reveal animation finishes.

        while (!_mazeGenerator.IsRevealComplete)
        {
            yield return null;
        }

        Debug.Log("Maze sequence completed.", this);

        // STEP 5: Spawn the player.
        _playerSpawner.SpawnPlayer(_configuration.StartCell);

        while (!_playerSpawner.IsPlayerSpawned &&
            !_playerSpawner.HasSpawnFailed)
        {
            yield return null;
        }

        if (_playerSpawner.HasSpawnFailed)
        {
            Debug.LogError("Player spawning failed.", this);

            _gameFlowCoroutine = null;
            yield break;
        }
        

        // Wait until the player's entrance animation finishes.

        while (!_playerSpawner.IsEntranceComplete)
        {
            yield return null;
        }

        Debug.Log("Player entrance sequence completed.", this);

        // STEP 6: Spawn the goal.

        _goalSpawner.SpawnGoal(_configuration.GoalCell);

        if (!_goalSpawner.IsGoalSpawned)
        {
            Debug.LogError(
                "GameFlowManager: Goal spawning failed.",
                this
            );

            _gameFlowCoroutine = null;
            yield break;
        }

        Debug.Log("Goal spawned successfully.", this);

        // STEP 7: Generate obstacles.

        bool _obstaclesGenerated =
            _obstacleGenerator.GenerateObstacles(_configuration);

        if (!_obstaclesGenerated)
        {
            Debug.LogError(
                "GameFlowManager: Obstacle generation failed.",
                this
            );

            _gameFlowCoroutine = null;
            yield break;
        }

        Debug.Log("Obstacle generation completed.", this);

        // Mark the game flow sequence as finished.

        Debug.Log("Level preparation completed!", this);

        _gameFlowCoroutine = null;
    }

    #endregion
}
