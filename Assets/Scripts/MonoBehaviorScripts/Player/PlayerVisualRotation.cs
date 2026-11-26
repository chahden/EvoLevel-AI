
using UnityEngine;

public class PlayerVisualRotation : MonoBehaviour
{
    [Header("Rotation Settings")]

    [SerializeField] private float _rotationSpeed = 35f;
    [SerializeField] private float _tiltAngle = 15f;
    [SerializeField] private float _tiltSpeed = 1.5f;

    private Quaternion _initialRotation;

    private void Start()
    {
        _initialRotation = transform.localRotation;
    }

    private void Update()
    {
        float time = Time.time * _tiltSpeed;

        float tiltX = Mathf.Sin(time) * _tiltAngle;
        float tiltZ = Mathf.Cos(time * 0.8f) * _tiltAngle;

        Quaternion tiltRotation = Quaternion.Euler(
            tiltX,
            0f,
            tiltZ
        );

        Quaternion spinRotation = Quaternion.Euler(
            0f,
            Time.time * _rotationSpeed,
            0f
        );

        transform.localRotation =
            _initialRotation * spinRotation * tiltRotation;
    }
}
