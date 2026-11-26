
using UnityEngine;

public class AuraRotation : MonoBehaviour
{
    [Header("Rotation Settings")]
    [SerializeField] private float _rotationSpeed = 15f;

    private void Update()
    {
        transform.Rotate(
            Vector3.up,
            _rotationSpeed * Time.deltaTime,
            Space.Self
        );

        transform.Rotate(
            Vector3.right,
            _rotationSpeed * 0.5f * Time.deltaTime,
            Space.Self
        );
    }
}
