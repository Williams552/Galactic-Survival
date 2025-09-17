using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class BuildingUIManager : MonoBehaviour
{
    public GameObject buttonPrefab; // Prefab for the building button
    public Transform contentParent; // Parent of Content in Scroll View
    public BaseBuildingManager baseBuildingManager; // Reference to BaseBuildingManager to access buildingPrefabs
    public Sprite selectionSprite; // Sprite for the selection effect
    private List<GameObject> buildingButtons = new List<GameObject>();
    private GameObject selectedButton; // Reference to the currently selected button

    void Start()
    {
        // Validate references early
        if (buttonPrefab == null)
        {
            Debug.LogError("BuildingUIManager: buttonPrefab is not assigned in the Inspector.");
            return;
        }
        if (contentParent == null)
        {
            Debug.LogError("BuildingUIManager: contentParent is not assigned in the Inspector.");
            return;
        }
        if (baseBuildingManager == null)
        {
            Debug.LogError("BuildingUIManager: baseBuildingManager is not assigned in the Inspector.");
            return;
        }

        GenerateBuildingButtons();

        // Initialize default selection (buildingIndex = 0) only if we have buttons
        if (baseBuildingManager.buildingPrefabs != null && baseBuildingManager.buildingPrefabs.Length > 0 && buildingButtons.Count > 0)
        {
            SelectBuilding(baseBuildingManager.buildingPrefabs[0], buildingButtons[0]);
        }
    }

    // The UI manager will own building-mode and preview visualization responsibilities.
    // These members back the preview and overlay created by the UI.
    private GameObject currentPreview;
    private GameObject currentGridOverlay;
    private LineRenderer rangeRenderer;

    // Toggle building mode from UI (called by keyboard or UI toggle)
    public void ToggleBuildingMode()
    {
        if (baseBuildingManager != null)
        {
            bool newMode = !baseBuildingManager.IsBuildingMode;
            baseBuildingManager.SetBuildingMode(newMode);
        }
        else
        {
            Debug.LogWarning("BuildingUIManager.ToggleBuildingMode: baseBuildingManager is null.");
        }
    }

    // Public entry used by BaseBuildingManager to show the preview
    public void ShowPreview()
    {
        if (currentPreview != null) return;

        if (baseBuildingManager == null)
        {
            Debug.LogWarning("BuildingUIManager.ShowPreview: baseBuildingManager is null; cannot create preview.");
            return;
        }

        // Use selectedBuildingIndex from BaseBuildingManager
        if (baseBuildingManager.buildingPrefabs == null || baseBuildingManager.buildingPrefabs.Length == 0)
        {
            Debug.LogWarning("BuildingUIManager.ShowPreview: buildingPrefabs is empty or null");
            return;
        }
        if (baseBuildingManager.selectedBuildingIndex < 0 || baseBuildingManager.selectedBuildingIndex >= baseBuildingManager.buildingPrefabs.Length)
        {
            Debug.LogWarning($"BuildingUIManager.ShowPreview: selectedBuildingIndex {baseBuildingManager.selectedBuildingIndex} is out of range");
            return;
        }

        var prefab = baseBuildingManager.buildingPrefabs[baseBuildingManager.selectedBuildingIndex];
        if (prefab == null)
        {
            Debug.LogWarning($"BuildingUIManager.ShowPreview: prefab at index {baseBuildingManager.selectedBuildingIndex} is null");
            return;
        }

        currentPreview = new GameObject("Building Preview");
        SpriteRenderer spriteRenderer = currentPreview.AddComponent<SpriteRenderer>();

        // Try to get a sprite from prefab's SpriteRenderer, or fallback to BuildingCore
        Sprite prefabSprite = null;
        var prefabSR = prefab.GetComponent<SpriteRenderer>();
        if (prefabSR != null) prefabSprite = prefabSR.sprite;
        if (prefabSprite == null)
        {
            var coreComp = prefab.GetComponent<BuildingCore>();
            if (coreComp != null && coreComp.GetComponent<SpriteRenderer>() != null) prefabSprite = coreComp.GetComponent<SpriteRenderer>().sprite;
            else
            {
                Debug.LogWarning($"BuildingUIManager.ShowPreview: prefab '{prefab.name}' has no SpriteRenderer or BuildingCore; legacy Building support removed.");
            }
        }

        if (prefabSprite == null)
        {
            Debug.LogWarning($"BuildingUIManager.ShowPreview: could not find a Sprite on prefab '{prefab.name}'");
        }
        spriteRenderer.sprite = prefabSprite;
        spriteRenderer.color = new Color(1f, 1f, 1f, 0.5f);

        currentPreview.transform.position = new Vector3(currentPreview.transform.position.x, currentPreview.transform.position.y, 0f);
    if (baseBuildingManager != null) currentPreview.transform.parent = baseBuildingManager.transform;

        // Obtain BuildingData from BuildingCore
        BuildingData buildingData = null;
        var coreDataComp = prefab.GetComponent<BuildingCore>();
        if (coreDataComp != null) buildingData = coreDataComp.data;
        else Debug.LogWarning($"BuildingUIManager.ShowPreview: prefab '{prefab.name}' has no BuildingCore; cannot show accurate data.");

        rangeRenderer = currentPreview.AddComponent<LineRenderer>();
        rangeRenderer.positionCount = 50;
        rangeRenderer.startWidth = 0.05f;
        rangeRenderer.endWidth = 0.05f;
        rangeRenderer.useWorldSpace = false;

        if (buildingData != null)
            DrawRangeCircle(buildingData.range);
        else
            Debug.LogWarning($"BuildingUIManager.ShowPreview: BuildingData not found on prefab '{prefab.name}', cannot draw range");
    }

    public void HidePreview()
    {
        if (currentPreview != null)
        {
            Destroy(currentPreview);
            currentPreview = null;
        }

        if (currentGridOverlay != null)
        {
            Destroy(currentGridOverlay);
            currentGridOverlay = null;
        }
    }

    // Called each frame by BaseBuildingManager to update preview position
    public void UpdatePreviewPosition(Vector3Int cellPosition)
    {
        if (currentPreview != null && baseBuildingManager != null && baseBuildingManager.gridLayout != null)
        {
            Vector3 worldPosition = baseBuildingManager.gridLayout.GetCellCenterWorld(cellPosition);
            currentPreview.transform.position = new Vector3(worldPosition.x, worldPosition.y, 0f);

            if (currentGridOverlay != null)
            {
                currentGridOverlay.transform.position = new Vector3(worldPosition.x, worldPosition.y, 0f);
            }
        }
    }

    // Vẽ tầm bắn (vòng tròn) cho preview sử dụng LineRenderer
    private void DrawRangeCircle(float range)
    {
        if (rangeRenderer == null) return;
        float angleStep = 360f / (rangeRenderer.positionCount - 1);
        for (int i = 0; i < rangeRenderer.positionCount; i++)
        {
            float angle = i * angleStep * Mathf.Deg2Rad;
            float x = Mathf.Sin(angle) * range;
            float y = Mathf.Cos(angle) * range;
            rangeRenderer.SetPosition(i, new Vector3(x, y, 0));
        }
    }

    // Toggle the scroll view visibility (UI owns the scroll view GameObject reference)
    public void ToggleScrollView(bool show)
    {
        if (baseBuildingManager != null && baseBuildingManager.scrollView != null)
        {
            baseBuildingManager.scrollView.SetActive(show);
        }
    }

    // Helper to check if pointer is over UI - used by BaseBuildingManager's input gating
    public bool IsPointerOverUIElement()
    {
        return UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
    }

    // Diagnostic helper: log component state and try quick fixes when a button is invisible
    private void CheckAndFixButtonVisibility(GameObject button)
    {
        if (button == null) return;
        var rt = button.GetComponent<RectTransform>();
        var img = button.GetComponent<UnityEngine.UI.Image>();
        var btn = button.GetComponent<UnityEngine.UI.Button>();
        var cg = button.GetComponent<UnityEngine.CanvasGroup>();

        Debug.Log($"[BuildingUIManager] Button instantiated. Rect={rt.anchoredPosition} size={rt.sizeDelta} anchorMin={rt.anchorMin} anchorMax={rt.anchorMax} pivot={rt.pivot}");

        if (cg != null)
        {
            Debug.Log($"[BuildingUIManager] CanvasGroup alpha={cg.alpha} interactable={cg.interactable} blocks={cg.blocksRaycasts}");
            if (cg.alpha == 0f) cg.alpha = 1f;
            cg.interactable = true; cg.blocksRaycasts = true;
        }

        // Ensure the Image component is enabled
        if (img != null && !img.enabled)
        {
            Debug.Log("[BuildingUIManager] Enabling disabled Image component on button.");
            img.enabled = true;
        }
        // Check image color alpha (transparent images are invisible)
        if (img != null)
        {
            Color c = img.color;
            Debug.Log($"[BuildingUIManager] Image.color = {c}");
            if (c.a == 0f)
            {
                Debug.Log("[BuildingUIManager] Image alpha is 0 — setting to 1.");
                c.a = 1f;
                img.color = c;
            }
        }

        // Ensure any child Text/TMP is enabled
        var texts = button.GetComponentsInChildren<UnityEngine.UI.Text>(true);
        foreach (var t in texts)
        {
            if (!t.enabled) { Debug.Log("[BuildingUIManager] Enabling disabled Text child."); t.enabled = true; }
            Debug.Log($"[BuildingUIManager] Text '{t.name}' color={t.color} fontSize={t.fontSize} enabled={t.enabled}");
            if (t.color.a == 0f) { var cc = t.color; cc.a = 1f; t.color = cc; Debug.Log("[BuildingUIManager] Restored Text alpha to 1."); }
        }

        var tmps = button.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true);
        foreach (var t in tmps)
        {
            if (!t.enabled) { Debug.Log("[BuildingUIManager] Enabling disabled TMP child."); t.enabled = true; }
            Debug.Log($"[BuildingUIManager] TMP '{t.name}' color={t.color} fontSize={t.fontSize} enabled={t.enabled}");
            if (t.color.a == 0f) { var cc = t.color; cc.a = 1f; t.color = cc; Debug.Log("[BuildingUIManager] Restored TMP alpha to 1."); }
        }

        // If the button still not visible, log deeper: check parent chain for disabled canvas groups
        var parent = button.transform.parent;
        bool anyParentInactive = false;
        while (parent != null)
        {
            var pcg = parent.GetComponent<UnityEngine.CanvasGroup>();
            if (pcg != null && pcg.alpha == 0f)
                Debug.LogWarning($"[BuildingUIManager] Parent {parent.name} has CanvasGroup alpha=0 which may hide children.");
            if (!parent.gameObject.activeInHierarchy) anyParentInactive = true;
            parent = parent.parent;
        }
        if (anyParentInactive)
        {
            Debug.LogWarning("[BuildingUIManager] One of the button's parents is inactive in hierarchy — this will hide the button.");
        }

        // Does this button accidentally have its own Canvas? That can cause render order issues.
        var ownCanvas = button.GetComponentInChildren<UnityEngine.Canvas>(true);
        if (ownCanvas != null)
        {
            Debug.LogWarning($"[BuildingUIManager] Button has a Canvas component on or under it (name={ownCanvas.gameObject.name}). This can interfere with intended Canvas rendering/sorting.");
        }

        // Check for parent Canvas to ensure the button is under a Canvas
        var canvas = button.GetComponentInParent<UnityEngine.Canvas>();
        if (canvas == null)
        {
            Debug.LogWarning("[BuildingUIManager] Button is not under any Canvas - it will not be rendered in UI.");
        }
    }

    // Generate buttons for buildings in the UI
    void GenerateBuildingButtons()
    {
        if (baseBuildingManager.buildingPrefabs == null)
        {
            Debug.LogWarning("BuildingUIManager: baseBuildingManager.buildingPrefabs is null.");
            return;
        }

        for (int i = 0; i < baseBuildingManager.buildingPrefabs.Length; i++)
        {
            GameObject buildingPrefab = baseBuildingManager.buildingPrefabs[i];
            if (buildingPrefab == null)
            {
                Debug.LogWarning($"BuildingUIManager: buildingPrefabs[{i}] is null, skipping.");
                continue;
            }

            // Require new BuildingCore (modular)
            BuildingCore coreComp = buildingPrefab.GetComponent<BuildingCore>();
            if (coreComp == null)
            {
                Debug.LogWarning($"BuildingUIManager: prefab {buildingPrefab.name} missing BuildingCore component; skipping.");
                continue;
            }
            BuildingData buildingData = coreComp.data;
            if (buildingData == null)
            {
                Debug.LogWarning($"BuildingUIManager: prefab {buildingPrefab.name} has no BuildingData assigned on BuildingCore; skipping.");
                continue;
            }

            // Create a button from the prefab and add it to the list
            // Use the overload that preserves the prefab's local transform (worldPositionStays = false)
            GameObject newButton = Instantiate(buttonPrefab, contentParent, false);
            // Ensure RectTransform is reset so LayoutGroup / GridLayout behave predictably
            var rt = newButton.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                rt.anchoredPosition = Vector2.zero;
            }
            buildingButtons.Add(newButton);

            // Diagnostic & auto-fix: if a button ends up invisible inside Content/Viewport,
            // it's usually due to RectTransform anchors/pivots, CanvasGroup alpha or disabled Image/Text.
            // Run a quick check and try to fix common problems, logging the state to console.
            CheckAndFixButtonVisibility(newButton);

            // Update button information safely (find children with null checks)
            var nameText = newButton.transform.Find("NameText");
            if (nameText != null && buildingData != null)
                nameText.GetComponent<Text>().text = buildingData.buildingName;

            var costText = newButton.transform.Find("CostText");
            if (costText != null && buildingData != null)
                costText.GetComponent<Text>().text = buildingData.cost.ToString();

            var imgTransform = newButton.transform.Find("BuildingImage");
            // Sprite should be on the BuildingCore (or prefab root)
            var sr = coreComp.GetComponent<SpriteRenderer>() ?? buildingPrefab.GetComponent<SpriteRenderer>();
            if (imgTransform != null && sr != null)
                imgTransform.GetComponent<Image>().sprite = sr.sprite;

            // Ensure SelectionImage is initially disabled
            var selTransform = newButton.transform.Find("SelectionImage");
            if (selTransform != null)
            {
                Image selectionImage = selTransform.GetComponent<Image>();
                selectionImage.sprite = selectionSprite;
                selectionImage.enabled = false;
            }

            // Assign the selection action to the button
            var btn = newButton.GetComponent<Button>();
            if (btn != null)
            {
                var capturedPrefab = buildingPrefab;
                btn.onClick.AddListener(() => SelectBuilding(capturedPrefab, newButton));
            }
            else
            {
                Debug.LogWarning("BuildingUIManager: buttonPrefab does not have a Button component.");
            }
        }
    }

    // Select a building and apply the selection effect
    public void SelectBuilding(GameObject buildingPrefab, GameObject button)
    {
        // Basic null-safety checks
        if (baseBuildingManager == null)
        {
            Debug.LogWarning("BuildingUIManager.SelectBuilding called but baseBuildingManager is null.");
            return;
        }
        if (buildingPrefab == null)
        {
            Debug.LogWarning("BuildingUIManager.SelectBuilding called with null buildingPrefab.");
            return;
        }
        if (button == null)
        {
            Debug.LogWarning("BuildingUIManager.SelectBuilding called with null button.");
            return;
        }

        int buildingIndex = -1;
        if (baseBuildingManager.buildingPrefabs != null)
        {
            buildingIndex = System.Array.IndexOf(baseBuildingManager.buildingPrefabs, buildingPrefab);
            if (buildingIndex >= 0)
            {
                baseBuildingManager.selectedBuildingIndex = buildingIndex;
            }
            else
            {
                Debug.LogWarning("BuildingUIManager: selected prefab not found in baseBuildingManager.buildingPrefabs.");
            }
        }

        // Reset the appearance of the previous button's SelectionImage (safe)
        if (selectedButton != null)
        {
            var prevSel = selectedButton.transform.Find("SelectionImage");
            if (prevSel != null)
            {
                var prevImg = prevSel.GetComponent<Image>();
                if (prevImg != null)
                    prevImg.enabled = false;
            }
        }

        // Set the appearance of the new selected button's SelectionImage (safe)
        selectedButton = button;
        var selTransform = selectedButton.transform.Find("SelectionImage");
        if (selTransform != null)
        {
            var img = selTransform.GetComponent<Image>();
            if (img != null)
            {
                if (selectionSprite != null) img.sprite = selectionSprite;
                img.enabled = true;
            }
            else
            {
                Debug.LogWarning("BuildingUIManager: SelectionImage exists but has no Image component.");
            }
        }
        else
        {
            Debug.LogWarning("BuildingUIManager: selected button missing SelectionImage child.");
        }

        // Safe debug name
    var coreComp = buildingPrefab.GetComponent<BuildingCore>();
    var bData = coreComp != null ? coreComp.data : null;
    var name = bData != null ? bData.buildingName : (buildingPrefab != null ? buildingPrefab.name : "<null>");
        Debug.Log("Selected building: " + name);
    }
}