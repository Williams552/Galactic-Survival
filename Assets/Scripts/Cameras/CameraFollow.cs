using UnityEngine;
using UnityEngine.EventSystems;

public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;
    [SerializeField] private float smoothTime = 0.3f;
    [SerializeField] private Vector3 offset;
    [SerializeField] private float mouseFollowFactor = 0.1f;
    [SerializeField] private float zoomSpeed = 2f;
    [SerializeField] private float minZoom = 5f;
    [SerializeField] private float maxZoom = 15f;

    private Vector3 velocity = Vector3.zero;
    private Camera cam;

    void Start()
    {
        cam = Camera.main;
    }

    void LateUpdate()
    {
        if (playerTransform == null) return;  // Nếu chưa có nhân vật nào được gán thì không làm gì

        Vector3 mousePosition = GetMouseWorldPosition();
        Vector3 targetPosition = playerTransform.position + offset;
        targetPosition += (mousePosition - playerTransform.position) * mouseFollowFactor;
        transform.position = Vector3.SmoothDamp(transform.position, targetPosition, ref velocity, smoothTime);
        HandleZoom();
    }

    private Vector3 GetMouseWorldPosition()
    {
        Vector3 mouseScreenPosition = Input.mousePosition;
        mouseScreenPosition.z = 0;  // Đặt z về 0 vì game 2D không cần z
        return cam.ScreenToWorldPoint(mouseScreenPosition);
    }

    private void HandleZoom()
    {
        // Kiểm tra xem con trỏ chuột có đang trên UI hay không
        if (IsPointerOverUIElement()) return; // Nếu trên UI thì không zoom

        float scrollData = Input.GetAxis("Mouse ScrollWheel");
        cam.orthographicSize -= scrollData * zoomSpeed;
        cam.orthographicSize = Mathf.Clamp(cam.orthographicSize, minZoom, maxZoom);
    }

    // Phương thức để gán nhân vật cho camera theo dõi
    public void SetTarget(Transform target)
    {
        playerTransform = target;
    }

    // Kiểm tra xem con trỏ chuột có đang nằm trên UI hay không
    private bool IsPointerOverUIElement()
    {
        return EventSystem.current.IsPointerOverGameObject();
    }
}
