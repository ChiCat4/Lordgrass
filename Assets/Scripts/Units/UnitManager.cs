using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UnitManager : MonoBehaviour
{
    [System.Serializable]
    private class UnitPrefabEntry
    {
        public UnitDefinition definition;
        public GameObject prefab;
    }

    [SerializeField] private HexGridGenerator gridGenerator;
    [SerializeField]
    private List<UnitPrefabEntry> unitPrefabs =
        new List<UnitPrefabEntry>();

    [Header("Тестовый юнит при запуске")]
    [SerializeField] private UnitDefinition testUnitDefinition;

    private readonly List<Unit> units = new List<Unit>();

    private IEnumerator Start()
    {
        if (gridGenerator == null)
        {
            gridGenerator = FindAnyObjectByType<HexGridGenerator>();
        }

        // Ждём, пока HexGridGenerator создаст клетки карты.
        yield return null;

        if (gridGenerator == null)
        {
            Debug.LogError("UnitManager: HexGridGenerator не найден.");
            yield break;
        }

        int centerColumn = (gridGenerator.MapWidth - 1) / 2;
        int centerRow = (gridGenerator.MapHeight - 1) / 2;
        int centerQ = centerColumn - (centerRow - (centerRow & 1)) / 2;

        HexTile centerTile = gridGenerator.GetTile(centerQ, centerRow);

        if (centerTile == null)
        {
            Debug.LogError("UnitManager: центральная клетка не найдена.");
            yield break;
        }

        centerTile.SetOwner(1);

        if (testUnitDefinition != null)
        {
            TrySpawnUnit(testUnitDefinition, centerTile, 1);
        }
    }

    public bool TrySpawnUnit(
        UnitDefinition unitDefinition,
        HexTile tile,
        int ownerId)
    {
        if (unitDefinition == null || tile == null)
        {
            Debug.LogWarning("UnitManager: не задан юнит или клетка.");
            return false;
        }

        if (tile.UnitOnTile != null || tile.BuildingOnTile != null)
        {
            Debug.LogWarning("UnitManager: клетка занята юнитом или зданием.");
            return false;
        }

        GameObject prefab = GetPrefab(unitDefinition);

        if (prefab == null)
        {
            Debug.LogError(
                $"UnitManager: для {unitDefinition.DisplayName} не назначен префаб."
            );
            return false;
        }

        GameObject instance = Instantiate(
            prefab,
            tile.transform.position,
            Quaternion.identity,
            transform
        );

        Unit unit = instance.GetComponent<Unit>();

        if (unit == null)
        {
            Debug.LogError(
                $"UnitManager: на префабе {prefab.name} нет компонента Unit."
            );
            Destroy(instance);
            return false;
        }

        unit.Initialize(unitDefinition, ownerId, tile);

        if (!tile.TryPlaceUnit(unit))
        {
            Destroy(instance);
            return false;
        }

        units.Add(unit);
        return true;
    }

    // Оставлено для совместимости с прежними вызовами SpawnUnit.
    public void SpawnUnit(
        UnitDefinition unitDefinition,
        HexTile tile,
        int ownerId)
    {
        TrySpawnUnit(unitDefinition, tile, ownerId);
    }

    private GameObject GetPrefab(UnitDefinition definition)
    {
        foreach (UnitPrefabEntry entry in unitPrefabs)
        {
            if (entry != null && entry.definition == definition)
            {
                return entry.prefab;
            }
        }

        return null;
    }
}