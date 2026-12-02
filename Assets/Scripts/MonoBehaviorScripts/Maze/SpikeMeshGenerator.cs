
using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
public class SpikeMeshGenerator : MonoBehaviour
{
    #region Unity Lifecycle

    private void Awake()
    {
        GenerateMesh();
    }

    #endregion

    #region Mesh Generation

    /// <summary>
    /// Generates a four-sided pyramid mesh
    /// centred around its local pivot.
    /// </summary>
    private void GenerateMesh()
    {
        Mesh _mesh = new Mesh();

        Vector3[] _vertices =
        {
            // Front face
            new Vector3(-0.5f, 0f, -0.5f),
            new Vector3(0f, 1f, 0f),
            new Vector3(0.5f, 0f, -0.5f),

            // Right face
            new Vector3(0.5f, 0f, -0.5f),
            new Vector3(0f, 1f, 0f),
            new Vector3(0.5f, 0f, 0.5f),

            // Back face
            new Vector3(0.5f, 0f, 0.5f),
            new Vector3(0f, 1f, 0f),
            new Vector3(-0.5f, 0f, 0.5f),

            // Left face
            new Vector3(-0.5f, 0f, 0.5f),
            new Vector3(0f, 1f, 0f),
            new Vector3(-0.5f, 0f, -0.5f),

            // Bottom face
            new Vector3(-0.5f, 0f, -0.5f),
            new Vector3(0.5f, 0f, -0.5f),
            new Vector3(0.5f, 0f, 0.5f),
            new Vector3(-0.5f, 0f, 0.5f)
        };

        int[] _triangles =
        {
            0, 1, 2,
            3, 4, 5,
            6, 7, 8,
            9, 10, 11,
            12, 14, 13,
            12, 15, 14
        };

        // Centre the mesh around its pivot.
        for (int _i = 0; _i < _vertices.Length; _i++)
        {
            _vertices[_i].y -= 0.5f;
        }

        _mesh.vertices = _vertices;
        _mesh.triangles = _triangles;

        _mesh.RecalculateNormals();
        _mesh.RecalculateBounds();

        GetComponent<MeshFilter>().mesh = _mesh;
    }

    #endregion
}
