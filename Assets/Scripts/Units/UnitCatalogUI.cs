using UnityEngine;
using UnityEngine.UI;

public class UnitCatalogUI : MonoBehaviour
{
    [SerializeField] private GameObject catalogPanel;
    [SerializeField] private HexGridGenerator gridGenerator;

    [SerializeField] private UnitDefinition peasant;
    [SerializeField] private UnitDefinition warrior;
    [SerializeField] private UnitDefinition knight;
    [SerializeField] private UnitDefinition crossbowman;
    [SerializeField] private UnitDefinition cavalry;
    [SerializeField] private UnitDefinition armored;
    [SerializeField] private UnitDefinition archer;

    [SerializeField] private Button peasantButton;
    [SerializeField] private Button warriorButton;
    [SerializeField] private Button knightButton;
    [SerializeField] private Button crossbowmanButton;
    [SerializeField] private Button cavalryButton;
    [SerializeField] private Button armoredButton;
    [SerializeField] private Button archerButton;
    [SerializeField] private GameObject cancelPlacementButton;
    private void Awake()
    {
        if (catalogPanel != null)
        {
            catalogPanel.SetActive(false);
        }

        peasantButton.onClick.AddListener(() => SelectUnit(peasant));
        warriorButton.onClick.AddListener(() => SelectUnit(warrior));
        knightButton.onClick.AddListener(() => SelectUnit(knight));
        crossbowmanButton.onClick.AddListener(() => SelectUnit(crossbowman));
        cavalryButton.onClick.AddListener(() => SelectUnit(cavalry));
        armoredButton.onClick.AddListener(() => SelectUnit(armored));
        archerButton.onClick.AddListener(() => SelectUnit(archer));

        if (cancelPlacementButton != null)
        {
            cancelPlacementButton.SetActive(false);

        }
    }

    public void OpenCatalog()
    {
        if (catalogPanel == null)
        {
            return;
        }

        // Если каталог открыт — закрываем его.
        if (catalogPanel.activeSelf)
        {
            catalogPanel.SetActive(false);
            return;
        }

        // Если каталог закрыт — отменяем текущее действие и открываем его.
        if (gridGenerator == null)
        {
            gridGenerator = FindAnyObjectByType<HexGridGenerator>();
        }

        if (gridGenerator != null)
        {
            gridGenerator.CancelCurrentAction();
        }

        catalogPanel.SetActive(true);
    }

    private void SelectUnit(UnitDefinition definition)
    {
        if (gridGenerator == null)
        {
            gridGenerator = FindAnyObjectByType<HexGridGenerator>();
        }

        if (gridGenerator == null || definition == null)
        {
            return;
        }

        if (gridGenerator.IsPlacingUnit &&
            gridGenerator.UnitToPlace == definition)
        {
            gridGenerator.CancelCurrentAction();
            catalogPanel.SetActive(false);
            return;
        }

        gridGenerator.CancelCurrentAction();
        gridGenerator.BeginUnitPlacement(definition, 1);
        catalogPanel.SetActive(false);
    }

    private void Update()
    {
        if (gridGenerator == null)
        {
            gridGenerator = FindAnyObjectByType<HexGridGenerator>();
        }

        if (cancelPlacementButton == null || gridGenerator == null)
        {
            return;
        }

        bool shouldShow = gridGenerator.IsPlacingUnit;

        if (cancelPlacementButton.activeSelf != shouldShow)
        {
            cancelPlacementButton.SetActive(shouldShow);
        }
    }

    public void CancelPlacement()
    {
        if (gridGenerator == null)
        {
            gridGenerator = FindAnyObjectByType<HexGridGenerator>();
        }

        if (gridGenerator != null)
        {
            gridGenerator.CancelCurrentAction();
        }
    }

}