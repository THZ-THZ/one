using UnityEngine;

public class IsometricCamera : MonoBehaviour
{
    [Header("视角移动设置")]
    public float panSpeed = 15f; // 移动速度

    [Header("视角缩放设置")]
    public float zoomSpeed = 10f;    // 滚轮缩放的灵敏度
    public float minZoom = 3f;       // 拉近的极限（用来微观欣赏细节，如斗拱）
    public float maxZoom = 15f;      // 拉远的极限（用来宏观规划园林/宫殿）
    public float smoothSpeed = 10f;  // 缩放时的平滑柔和度

    private Vector3 forwardDir;
    private Vector3 rightDir;

    private Camera cam;
    private float targetZoom; // 记录玩家期望的缩放大小

    void Start()
    {
        // 获取摄像机组件
        cam = GetComponent<Camera>();

        // 确保一开始的缩放值等于摄像机当前的设定值
        targetZoom = cam.orthographicSize;

        // 提取摄像机朝向的 XZ 平面向量 (忽略 Y 轴的倾斜角度)
        forwardDir = transform.forward;
        forwardDir.y = 0;
        forwardDir.Normalize();

        rightDir = transform.right;
        rightDir.y = 0;
        rightDir.Normalize();
    }

    void Update()
    {
        HandleMovement();
        HandleZoom();
    }

    // 处理 WASD 平移移动
    void HandleMovement()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        if (h != 0 || v != 0)
        {
            Vector3 moveDirection = (forwardDir * v + rightDir * h).normalized;
            transform.Translate(moveDirection * panSpeed * Time.deltaTime, Space.World);
        }
    }

    // 处理鼠标滚轮缩放
    void HandleZoom()
    {
        // 获取鼠标滚轮的滚动数值 (向上滚是正数，向下滚是负数)
        float scrollData = Input.GetAxis("Mouse ScrollWheel");

        if (scrollData != 0f)
        {
            // 更新目标缩放大小
            // 注意：正交相机 Size 越小，画面放得越大（越近），所以这里用减号
            targetZoom -= scrollData * zoomSpeed;

            // 限制缩放范围，防止无限缩小或放大
            targetZoom = Mathf.Clamp(targetZoom, minZoom, maxZoom);
        }

        // 使用 Lerp (线性插值) 让摄像机的 Size 丝滑地过渡到目标值
        if (Mathf.Abs(cam.orthographicSize - targetZoom) > 0.01f)
        {
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetZoom, Time.deltaTime * smoothSpeed);
        }
    }
}