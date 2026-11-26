
using UnityEngine;

public class PlayerAuraFollow : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform _player;

    private void LateUpdate()
    {
        if (_player == null)
        {
            return;
        }

        transform.position = _player.position;
    }
}
