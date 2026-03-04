using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;

public enum GameMode
{
    Normal,
    Building,
    Demolishing
}

[System.Serializable]
public class BuildingType
{
    public string buildingName;
    public GameObject prefab;
    public Vector2Int size;
}

public class GridBuildingManager : MonoBehaviour
{
    [Header("核心配置")]
    public Grid grid;
    public LayerMask groundLayer;
    public LayerMask buildingLayer;

    [Header("建筑清单 (对应 1-6 键)")]
    public List<BuildingType> buildingTypes;

    [Header("UI 快捷栏设置")]
    public GameObject hotbarPanel;
    public Image[] uiSlots;
    public Color normalColor = new Color(0.8f, 0.8f, 0.8f, 0.5f);
    public Color selectedColor = new Color(0.2f, 1f, 0.4f, 0.8f);

    [Header("当前状态 (仅供查看)")]
    public GameMode currentMode = GameMode.Normal;

    private int currentSelectedIndex = 0;
    private bool isRotated = false;
    private GameObject indicator;
    private Dictionary<Vector3Int, GameObject> occupiedCells = new Dictionary<Vector3Int, GameObject>();

    // --- 拆除模式专属变量 ---
    private float destroyTimer = 0f;
    private GameObject targetToDestroy = null;
    private GameObject hoveredBuilding = null; // 记录当前鼠标悬停的建筑（用于发红光）

    void Start()
    {
        SetMode(GameMode.Normal);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Z)) SetMode(GameMode.Building);
        if (Input.GetKeyDown(KeyCode.C)) SetMode(GameMode.Demolishing);
        if (Input.GetKeyDown(KeyCode.Escape)) SetMode(GameMode.Normal);

        switch (currentMode)
        {
            case GameMode.Normal:
                break;
            case GameMode.Building:
                HandleBuildingInput();
                UpdateIndicator();
                HandleBuilding();
                break;
            case GameMode.Demolishing:
                UpdateDemolishHover(); // <--- 新增：处理悬停红光
                HandleDestruction();
                break;
        }
    }

    void SetMode(GameMode newMode)
    {
        // 退出拆除模式前，记得把红光清掉
        if (currentMode == GameMode.Demolishing)
        {
            ClearHoverHighlight();
        }

        currentMode = newMode;

        if (indicator != null)
        {
            Destroy(indicator);
            indicator = null;
        }
        destroyTimer = 0f;
        targetToDestroy = null;

        if (hotbarPanel != null)
        {
            hotbarPanel.SetActive(currentMode == GameMode.Building);
        }

        if (currentMode == GameMode.Building)
        {
            Debug.Log("一椽岁久：进入【营建模式】 (按 Esc 退出)");
            SelectBuilding(currentSelectedIndex);
        }
        else if (currentMode == GameMode.Demolishing)
        {
            Debug.Log("一椽岁久：进入【拆除模式】 (长按右键拆除古建)");
        }
        else
        {
            Debug.Log("一椽岁久：进入【游历模式】 (初始状态)");
        }
    }

    // ==========================================
    // 建造模式代码 (保持不变)
    // ==========================================
    void HandleBuildingInput()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) SelectBuilding(0);
        if (Input.GetKeyDown(KeyCode.Alpha2)) SelectBuilding(1);
        if (Input.GetKeyDown(KeyCode.Alpha3)) SelectBuilding(2);
        if (Input.GetKeyDown(KeyCode.Alpha4)) SelectBuilding(3);
        if (Input.GetKeyDown(KeyCode.Alpha5)) SelectBuilding(4);
        if (Input.GetKeyDown(KeyCode.Alpha6)) SelectBuilding(5);

        if (Input.GetKeyDown(KeyCode.R) && indicator != null)
        {
            isRotated = !isRotated;
            indicator.transform.Rotate(0, 90, 0);
        }
    }

    void SelectBuilding(int index)
    {
        if (index < 0 || index >= buildingTypes.Count) return;
        currentSelectedIndex = index;
        isRotated = false;

        for (int i = 0; i < uiSlots.Length; i++)
        {
            if (uiSlots[i] != null) uiSlots[i].color = (i == index) ? selectedColor : normalColor;
        }

        if (indicator != null) Destroy(indicator);
        indicator = Instantiate(buildingTypes[index].prefab);

        foreach (Collider c in indicator.GetComponentsInChildren<Collider>())
        {
            c.enabled = false;
        }
    }

    void UpdateIndicator()
    {
        if (indicator == null) return;

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, groundLayer))
        {
            Vector3Int cellPos = grid.WorldToCell(hit.point);
            Vector2Int currentSize = GetCurrentSize();

            Vector3 worldPos = grid.CellToWorld(cellPos);
            worldPos.x += currentSize.x * grid.cellSize.x * 0.5f;
            worldPos.z += currentSize.y * grid.cellSize.z * 0.5f;

            indicator.transform.position = worldPos;

            bool canPlace = CanPlaceBuilding(cellPos, currentSize);
            Color highlightColor = canPlace ? new Color(0.2f, 1f, 0.4f, 0.5f) : new Color(1f, 0.2f, 0.2f, 0.5f);

            MaterialPropertyBlock propBlock = new MaterialPropertyBlock();
            foreach (Renderer r in indicator.GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(propBlock);
                propBlock.SetColor("_BaseColor", highlightColor);
                r.SetPropertyBlock(propBlock);
            }
        }
    }

    Vector2Int GetCurrentSize()
    {
        Vector2Int baseSize = buildingTypes[currentSelectedIndex].size;
        return isRotated ? new Vector2Int(baseSize.y, baseSize.x) : baseSize;
    }

    bool CanPlaceBuilding(Vector3Int startCell, Vector2Int size)
    {
        for (int x = 0; x < size.x; x++)
        {
            for (int z = 0; z < size.y; z++)
            {
                Vector3Int checkPos = new Vector3Int(startCell.x + x, 0, startCell.z + z);
                if (occupiedCells.ContainsKey(checkPos)) return false;
            }
        }

        Vector3 center = grid.CellToWorld(startCell) + new Vector3(size.x * grid.cellSize.x * 0.5f, 0.5f, size.y * grid.cellSize.z * 0.5f);
        Vector3 halfExtents = new Vector3(size.x * grid.cellSize.x * 0.5f - 0.1f, 0.5f, size.y * grid.cellSize.z * 0.5f - 0.1f);

        if (Physics.CheckBox(center, halfExtents, Quaternion.identity, buildingLayer)) return false;

        return true;
    }

    void HandleBuilding()
    {
        if (Input.GetMouseButtonDown(0) && !EventSystem.current.IsPointerOverGameObject())
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 100f, groundLayer))
            {
                Vector3Int cellPos = grid.WorldToCell(hit.point);
                Vector2Int currentSize = GetCurrentSize();

                if (CanPlaceBuilding(cellPos, currentSize))
                {
                    GameObject newBuilding = Instantiate(buildingTypes[currentSelectedIndex].prefab, indicator.transform.position, indicator.transform.rotation);

                    for (int x = 0; x < currentSize.x; x++)
                    {
                        for (int z = 0; z < currentSize.y; z++)
                        {
                            Vector3Int occupyPos = new Vector3Int(cellPos.x + x, 0, cellPos.z + z);
                            occupiedCells.Add(occupyPos, newBuilding);
                        }
                    }
                }
            }
        }
    }

    // ==========================================
    // 拆除模式专属逻辑
    // ==========================================

    // 核心新增：处理鼠标悬停红光
    void UpdateDemolishHover()
    {
        // 如果正在长按右键拆除，就不要乱闪红光了，保持锁定目标
        if (Input.GetMouseButton(1)) return;

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, buildingLayer))
        {
            GameObject hitBuilding = hit.collider.gameObject;

            // 只有当鼠标移到了新的建筑上时，才更新高亮
            if (hitBuilding != hoveredBuilding)
            {
                ClearHoverHighlight(); // 清除旧的高亮
                hoveredBuilding = hitBuilding;

                // 给新悬停的建筑叠上一层淡淡的红色警告
                MaterialPropertyBlock propBlock = new MaterialPropertyBlock();
                foreach (Renderer r in hoveredBuilding.GetComponentsInChildren<Renderer>())
                {
                    r.GetPropertyBlock(propBlock);
                    // 叠加红色 (Tint)
                    propBlock.SetColor("_BaseColor", new Color(1f, 0.3f, 0.3f, 1f));
                    r.SetPropertyBlock(propBlock);
                }
            }
        }
        else
        {
            // 如果鼠标移到了空地上，清除高亮
            ClearHoverHighlight();
        }
    }

    // 清除建筑上的红光，恢复原本材质
    void ClearHoverHighlight()
    {
        if (hoveredBuilding != null)
        {
            foreach (Renderer r in hoveredBuilding.GetComponentsInChildren<Renderer>())
            {
                // 传入 null 即可清除所有的 PropertyBlock 覆盖，完美恢复原本的颜色和材质！
                r.SetPropertyBlock(null);
            }
            hoveredBuilding = null;
        }
    }

    void HandleDestruction()
    {
        if (Input.GetMouseButton(1))
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 100f, buildingLayer))
            {
                if (targetToDestroy != hit.collider.gameObject)
                {
                    targetToDestroy = hit.collider.gameObject;
                    destroyTimer = 0f;
                }

                destroyTimer += Time.deltaTime;

                if (destroyTimer >= 2f)
                {
                    List<Vector3Int> keysToRemove = new List<Vector3Int>();
                    foreach (var kvp in occupiedCells)
                    {
                        if (kvp.Value == targetToDestroy) keysToRemove.Add(kvp.Key);
                    }
                    foreach (var key in keysToRemove) occupiedCells.Remove(key);

                    Destroy(targetToDestroy);

                    // 重置状态
                    targetToDestroy = null;
                    hoveredBuilding = null; // 连同悬停记录一起清掉
                    destroyTimer = 0f;
                    Debug.Log("一椽岁久：建筑已拆除整理。");
                }
            }
        }
        else
        {
            destroyTimer = 0f;
            targetToDestroy = null;
        }
    }
}