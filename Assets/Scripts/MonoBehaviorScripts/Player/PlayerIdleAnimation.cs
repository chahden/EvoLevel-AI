
using UnityEngine;

public class PlayerIdleAnimation : MonoBehaviour
{
    [Header("Floating Animation")]
    [SerializeField] private float _floatAmplitude = 0.08f;
    [SerializeField] private float _floatSpeed = 2f;

    private Vector3 _startPosition;

    private void Start()
    {
        _startPosition = transform.localPosition;
    }

    private void Update()
    {
        float _newY = _startPosition.y +
            Mathf.Sin(Time.time * _floatSpeed) * _floatAmplitude;

        transform.localPosition = new Vector3(
            _startPosition.x,
            _newY,
            _startPosition.z
        );
    }
}
