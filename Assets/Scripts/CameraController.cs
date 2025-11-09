using UnityEngine;

public class CameraController : MonoBehaviour
{
    private Transform _playerTransform;

    private void Start()
    {
        _playerTransform = GameManager.Instance.playerContainer.transform;
    }
        
    private void LateUpdate()
    {
        if (_playerTransform == null) return;
        var playerPos = _playerTransform.position;
        transform.position = new Vector3(playerPos.x, playerPos.y, transform.position.z);
    }
}