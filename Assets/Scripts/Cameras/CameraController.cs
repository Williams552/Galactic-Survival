using UnityEngine;
using Cinemachine;

public class CameraController : MonoBehaviour
{
    [SerializeField] private CinemachineVirtualCamera virtualCamera; // Tham chiếu đến CinemachineVirtualCamera
    [SerializeField] private float minZoom = 30f;  // Giới hạn zoom in (FOV nhỏ nhất)
    [SerializeField] private float maxZoom = 70f;  // Giới hạn zoom out (FOV lớn nhất)
    [SerializeField] private float zoomSpeed = 10f; // Tốc độ zoom

    private float currentZoomLevel;

    void Start()
    {
        if (virtualCamera == null)
        {
            Debug.LogError("Cinemachine Virtual Camera chưa được gán!");
            return;
        }

        // Khởi tạo zoom level hiện tại từ FOV của virtualCamera
        currentZoomLevel = virtualCamera.m_Lens.FieldOfView;
    }

    void Update()
    {
        HandleZoom();
    }

    // Xử lý zoom bằng con lăn chuột
    void HandleZoom()
    {
        // Lấy input từ con lăn chuột (chuột lăn lên sẽ là giá trị dương, chuột lăn xuống sẽ là giá trị âm)
        float scrollInput = Input.GetAxis("Mouse ScrollWheel");

        if (scrollInput != 0f)
        {
            // Cập nhật giá trị zoom dựa trên input từ con lăn chuột
            currentZoomLevel -= scrollInput * zoomSpeed;
            currentZoomLevel = Mathf.Clamp(currentZoomLevel, minZoom, maxZoom); // Giới hạn zoom trong phạm vi cho phép

            // Cập nhật Field of View của camera
            virtualCamera.m_Lens.FieldOfView = currentZoomLevel;
        }
    }
}
