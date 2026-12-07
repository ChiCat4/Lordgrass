using System.Collections.Generic;
using UnityEngine;

public class HexGridGenerator : MonoBehaviour
{
    [Header("Размер карты")]

    [Min(1)]
    [SerializeField] private int mapWidth = 20;

    [Min(1)]
    [SerializeField] private int mapHeight = 12;

    // Расстояние между центрами соседних гексов.
    [Min(0.1f)]
    [SerializeField] private float hexSize = 1f;


    [Header("Генерация суши")]

    // Какая доля карты будет занята землёй.
    // Например, 0.7 — примерно 70% суши и 30% пустых мест.
    [Range(0.1f, 1f)]
    [SerializeField] private float landCoverage = 0.7f;


    [Header("Повторяемость карты")]

    // Включено: при каждой генерации используется новый Seed.
    // Выключено: при одинаковом Seed карта будет повторяться.
    [SerializeField] private bool useRandomSeed = true;

    [SerializeField] private int seed = 12345;


    [Header("Префаб клетки")]

    // Назначьте здесь префаб, на котором есть компонент HexTile.
    [SerializeField] private HexTile tilePrefab;


    // Храним только землю.
    // Если клетки нет в словаре, значит в этом месте пустота.
    private readonly Dictionary<Vector2Int, HexTile> landTiles =
        new Dictionary<Vector2Int, HexTile>();

    private readonly List<HexTile> spawnedTiles =
        new List<HexTile>();

    private HexTile selectedTile;
    private System.Random random;
    private Unit selectedUnit;
    private readonly HashSet<HexTile> reachableTiles =
    new HashSet<HexTile>();

    public int ActiveSeed { get; private set; }

    public int MapWidth => mapWidth;
    public int MapHeight => mapHeight;


    // Шесть соседних направлений в гексагональной сетке.
    private static readonly Vector2Int[] NeighborDirections =
    {
        new Vector2Int( 1,  0),
        new Vector2Int( 1, -1),
        new Vector2Int( 0, -1),
        new Vector2Int(-1,  0),
        new Vector2Int(-1,  1),
        new Vector2Int( 0,  1)
    };


    private void Start()
    {
        Regenerate();
    }


    /// <summary>
    /// Создаёт новую карту с текущими настройками из Inspector.
    /// </summary>
    public void Regenerate()
    {
        if (tilePrefab == null)
        {
            Debug.LogError(
                "HexGridGenerator: назначьте префаб клетки в поле Tile Prefab."
            );
            return;
        }

        mapWidth = Mathf.Max(1, mapWidth);
        mapHeight = Mathf.Max(1, mapHeight);

        ClearOldTiles();

        ActiveSeed = useRandomSeed
            ? System.Environment.TickCount
            : seed;

        random = new System.Random(ActiveSeed);

        // Создаём все позиции прямоугольной сетки.
        HashSet<Vector2Int> possibleCells = CreatePossibleCells();

        // Выращиваем от центра связную область суши.
        HashSet<Vector2Int> landCoordinates =
            GrowConnectedLand(possibleCells);

        // Создаём объекты только на суше.
        CreateLandTiles(landCoordinates);

        Debug.Log(
            $"Карта создана: {mapWidth} x {mapHeight}, " +
            $"земельных клеток: {landTiles.Count}, Seed: {ActiveSeed}."
        );
    }


    /// <summary>
    /// Меняет размер карты и сразу создаёт её заново.
    /// Например: GenerateMap(30, 18).
    /// </summary>
    public void GenerateMap(int width, int height)
    {
        mapWidth = Mathf.Max(1, width);
        mapHeight = Mathf.Max(1, height);

        Regenerate();
    }


    /// <summary>
    /// Ищет земельную клетку по координатам.
    /// Возвращает null, если там пустота или координаты вне карты.
    /// </summary>
    public HexTile GetTile(int q, int r)
    {
        landTiles.TryGetValue(new Vector2Int(q, r), out HexTile tile);
        return tile;
    }


    /// <summary>
    /// Проверяет, есть ли земля по этим координатам.
    /// false означает пустое место.
    /// </summary>
    public bool IsLand(int q, int r)
    {
        return landTiles.ContainsKey(new Vector2Int(q, r));
    }


    /// <summary>
    /// Возвращает список существующих соседей клетки.
    /// Пустые места в список не входят.
    /// </summary>
    public List<HexTile> GetNeighbors(HexTile tile)
    {
        List<HexTile> neighbors = new List<HexTile>();

        if (tile == null)
        {
            return neighbors;
        }

        foreach (Vector2Int direction in NeighborDirections)
        {
            HexTile neighbor = GetTile(
                tile.Q + direction.x,
                tile.R + direction.y
            );

            if (neighbor != null)
            {
                neighbors.Add(neighbor);
            }
        }

        return neighbors;
    }
    public void RefreshTerritoryVisuals()
    {
        foreach (HexTile tile in spawnedTiles)
        {
            if (tile != null)
            {
                tile.RefreshTerritoryVisuals();
            }
        }
    }


    /// <summary>
    /// Выбирает клетку и снимает выделение с предыдущей.
    /// Вызывается скриптом HexTile при клике.
    /// </summary>
    public void SelectTile(HexTile tile)
    {

        if (unitToPlace != null)
        {
            if (!placementTiles.Contains(tile))
            {
                return;
            }

            UnitManager unitManager = FindAnyObjectByType<UnitManager>();

            if (unitManager != null &&
                unitManager.TrySpawnUnit(unitToPlace, tile, placingOwnerId))
            {
                // На нейтральной или чужой клетке юнит захватывает её только
                // при постановке здесь:
                tile.SetOwner(placingOwnerId);

                unitToPlace = null;
                placingOwnerId = 0;
                placementTiles.Clear();
                ClearSelectionVisuals();
            }

            return;
        }

        if (tile == null)
        {
            return;
        }
        if (selectedUnit != null && reachableTiles.Contains(tile))
        {
            HexTile startingTile = selectedUnit.CurrentTile;
            int unitOwnerId = selectedUnit.OwnerId;
            bool targetWasUnowned = tile.OwnerId != unitOwnerId;

            if (selectedUnit.MoveToTile(tile))
            {
                bool capturedOnPath =
                   CaptureTerritoryAlongPath
                   (
                     startingTile,
                     tile,
                     unitOwnerId,
                     selectedUnit
                   );

                if (capturedOnPath)
                {
                    Debug.Log($"Захвачена территория на пути к ({tile.Q}, {tile.R}).");
                }
                else
                {
                    Debug.Log($"Юнит перемещён на ({tile.Q}, {tile.R}).");
                }

                ClearSelectionVisuals();
                selectedUnit = null;
                selectedTile = null;
                return;
            }
        }

        // Сначала проверяем ход, пока список доступных клеток ещё не очищен.
        if (selectedUnit != null &&
     reachableTiles.Contains(tile) &&
     selectedUnit.MoveToTile(tile))
        {
            int unitOwnerId = selectedUnit.OwnerId;
            bool capturedTile = tile.OwnerId != unitOwnerId;

            tile.SetOwner(unitOwnerId);

            if (capturedTile)
            {
                Debug.Log($"Захвачена клетка ({tile.Q}, {tile.R}).");
            }
            else
            {
                Debug.Log($"Юнит перемещён на ({tile.Q}, {tile.R}).");
            }

            ClearSelectionVisuals();
            selectedUnit = null;
            selectedTile = null;
            return;
        }

        // Только после проверки хода снимаем прежнюю подсветку.
        ClearSelectionVisuals();

        selectedTile = tile;
        selectedTile.SetSelected(true);

        if (tile.UnitOnTile != null)
        {
            selectedUnit = tile.UnitOnTile;

            SetMapDimmed(true);

            if (selectedUnit.Definition == null)
            {
                Debug.LogError(
                    $"У юнита на клетке ({tile.Q}, {tile.R}) не назначен UnitDefinition. " +
                    "Проверьте создание юнита в UnitManager."
                );

                selectedUnit = null;
                return;
            }

            foreach (HexTile reachableTile in GetReachableTiles(selectedUnit))
            {
                reachableTile.SetSelected(true);
                reachableTiles.Add(reachableTile);
            }

            Debug.Log($"Выбран юнит: {selectedUnit.Definition.DisplayName}");
        }
        else
        {
            selectedUnit = null;
            Debug.Log($"Выбрана пустая клетка ({tile.Q}, {tile.R}).");
        }
    }
    public bool IsPlacingUnit => unitToPlace != null;
    public UnitDefinition UnitToPlace => unitToPlace;

    public void CancelCurrentAction()
    {
        foreach (HexTile tile in placementTiles)
        {
            if (tile != null)
            {
                tile.SetSelected(false);
            }
        }

        placementTiles.Clear();
        unitToPlace = null;
        placingOwnerId = 0;

        ClearSelectionVisuals();

        selectedUnit = null;
        selectedTile = null;
    }
    private bool CaptureTerritoryAlongPath(
    HexTile startTile,
    HexTile targetTile,
    int ownerId,
    Unit unit)
    {
        if (startTile == null || targetTile == null)
        {
            return false;
        }

        int maxCaptures =
            unit != null &&
            unit.Definition != null &&
            unit.Definition.Type == UnitType.Cavalry
                ? 2
                : 1;

        var startState = (tile: startTile, captures: 0);
        var queue = new Queue<(HexTile tile, int captures)>();
        var visited = new HashSet<(HexTile tile, int captures)>();
        var previous =
            new Dictionary<
                (HexTile tile, int captures),
                (HexTile tile, int captures)>();

        queue.Enqueue(startState);
        visited.Add(startState);

        var targetState = startState;
        bool foundPath = false;

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();

            if (current.tile == targetTile)
            {
                targetState = current;
                foundPath = true;
                break;
            }

            foreach (HexTile neighbor in GetNeighbors(current.tile))
            {
                if (neighbor == null)
                {
                    continue;
                }

                // Не прокладываем путь через занятые клетки,
                // кроме конечной: там уже может стоять переместившийся юнит.
                if (neighbor != targetTile &&
                    (neighbor.UnitOnTile != null ||
                     neighbor.BuildingOnTile != null))
                {
                    continue;
                }

                int captures =
                    current.captures +
                    (neighbor.OwnerId != ownerId ? 1 : 0);

                // Не допускаем длинную цепочку чужих клеток.
                if (captures > maxCaptures)
                {
                    continue;
                }

                var next = (tile: neighbor, captures: captures);

                if (!visited.Add(next))
                {
                    continue;
                }

                previous[next] = current;
                queue.Enqueue(next);
            }
        }

        if (!foundPath)
        {
            return false;
        }

        bool capturedAnyTile = false;
        var pathState = targetState;

        while (pathState.tile != startTile)
        {
            if (pathState.tile.OwnerId != ownerId)
            {
                pathState.tile.SetOwner(ownerId);
                capturedAnyTile = true;
            }

            pathState = previous[pathState];
        }

        return capturedAnyTile;
    }

    private void SetMapDimmed(bool isDimmed)
    {
        foreach (HexTile tile in spawnedTiles)
        {
            if (tile != null)
            {
                tile.SetDimmed(isDimmed);
            }
        }
    }
    private void ClearSelectionVisuals()
    {
        if (selectedTile != null)
        {
            selectedTile.SetSelected(false);
        }

        foreach (HexTile tile in reachableTiles)
        {
            if (tile != null)
            {
                tile.SetSelected(false);
            }
        }

        reachableTiles.Clear();
        SetMapDimmed(false);
    }
    private HashSet<HexTile> GetReachableTiles(Unit unit)
    {
        HashSet<HexTile> result = new HashSet<HexTile>();

        if (unit == null || unit.CurrentTile == null || unit.Definition == null)
        {
            return result;
        }

        HexTile startingTile = unit.CurrentTile;

        // Сохраняем обычную дальность хода, включая бонус +4
        // при движении по своей земле.
        int friendlyRange = unit.IsOnFriendlyLand()
            ? unit.GetStepRange(startingTile)
            : 0;

        int captureRange = unit.Definition.StepRangeToCapture;

        // Сначала находим клетки своей земли, куда юнит может дойти.
        Queue<HexTile> moveQueue = new Queue<HexTile>();
        Dictionary<HexTile, int> moveDistances =
            new Dictionary<HexTile, int>();

        moveQueue.Enqueue(startingTile);
        moveDistances[startingTile] = 0;

        while (moveQueue.Count > 0)
        {
            HexTile currentTile = moveQueue.Dequeue();
            int currentDistance = moveDistances[currentTile];

            if (currentDistance >= friendlyRange)
            {
                continue;
            }

            foreach (HexTile neighbor in GetNeighbors(currentTile))
            {
                if (moveDistances.ContainsKey(neighbor))
                {
                    continue;
                }

                // Обычным ходом идём только по свободной своей земле.
                if (neighbor.OwnerId != unit.OwnerId ||
                    neighbor.UnitOnTile != null ||
                    neighbor.BuildingOnTile != null)
                {
                    continue;
                }

                int distance = currentDistance + 1;
                moveDistances[neighbor] = distance;
                moveQueue.Enqueue(neighbor);
                result.Add(neighbor);
            }
        }

        if (captureRange <= 0)
        {
            return result;
        }

        // С каждой клетки, до которой можно дойти по своей земле,
        // ищем цель захвата в пределах настроенной дальности.
        foreach (HexTile moveTile in moveDistances.Keys)
        {
            Queue<HexTile> captureQueue = new Queue<HexTile>();
            Dictionary<HexTile, int> captureDistances =
                new Dictionary<HexTile, int>();

            captureQueue.Enqueue(moveTile);
            captureDistances[moveTile] = 0;

            while (captureQueue.Count > 0)
            {
                HexTile currentTile = captureQueue.Dequeue();
                int currentDistance = captureDistances[currentTile];

                if (currentDistance >= captureRange)
                {
                    continue;
                }

                foreach (HexTile neighbor in GetNeighbors(currentTile))
                {
                    if (captureDistances.ContainsKey(neighbor) ||
                        neighbor.UnitOnTile != null ||
                        neighbor.BuildingOnTile != null)
                    {
                        continue;
                    }

                    int distance = currentDistance + 1;

                    if (neighbor.OwnerId != unit.OwnerId)
                    {
                        // Чужая или нейтральная клетка — цель захвата.
                        result.Add(neighbor);
                    }

                    // Продолжаем считать расстояние и через нейтральные/чужие клетки,
                    // чтобы дальность захвата 2 охватывала и клетку за первой.
                    if (distance < captureRange)
                    {
                        captureDistances[neighbor] = distance;
                        captureQueue.Enqueue(neighbor);
                    }
                }
            }
        }

        return result;
    }

    // Создаёт координаты всех мест прямоугольной карты.
    private HashSet<Vector2Int> CreatePossibleCells()
    {
        HashSet<Vector2Int> cells = new HashSet<Vector2Int>();

        for (int row = 0; row < mapHeight; row++)
        {
            for (int column = 0; column < mapWidth; column++)
            {
                cells.Add(OffsetToAxial(column, row));
            }
        }

        return cells;
    }


    // Постепенно растит землю от центра.
    // Каждая новая клетка добавляется рядом с уже существующей,
    // поэтому земля получается связной.
    private HashSet<Vector2Int> GrowConnectedLand(
        HashSet<Vector2Int> possibleCells)
    {
        HashSet<Vector2Int> land = new HashSet<Vector2Int>();

        if (possibleCells.Count == 0)
        {
            return land;
        }

        Vector2Int center = OffsetToAxial(
            (mapWidth - 1) / 2,
            (mapHeight - 1) / 2
        );

        land.Add(center);

        int targetLandCount = Mathf.RoundToInt(
            possibleCells.Count * landCoverage
        );

        targetLandCount = Mathf.Clamp(
            targetLandCount,
            1,
            possibleCells.Count
        );

        // Frontier — возможные клетки, соседние с сушей.
        List<Vector2Int> frontier = new List<Vector2Int>();
        HashSet<Vector2Int> frontierSet = new HashSet<Vector2Int>();

        AddNeighborsToFrontier(
            center,
            possibleCells,
            land,
            frontier,
            frontierSet
        );

        while (land.Count < targetLandCount && frontier.Count > 0)
        {
            int randomIndex = random.Next(frontier.Count);
            Vector2Int nextCell = frontier[randomIndex];

            frontier.RemoveAt(randomIndex);
            frontierSet.Remove(nextCell);

            land.Add(nextCell);

            AddNeighborsToFrontier(
                nextCell,
                possibleCells,
                land,
                frontier,
                frontierSet
            );
        }

        return land;
    }


    // Находит возможные соседние клетки для роста суши.
    private void AddNeighborsToFrontier(
        Vector2Int cell,
        HashSet<Vector2Int> possibleCells,
        HashSet<Vector2Int> land,
        List<Vector2Int> frontier,
        HashSet<Vector2Int> frontierSet)
    {
        foreach (Vector2Int direction in NeighborDirections)
        {
            Vector2Int neighbor = cell + direction;

            if (!possibleCells.Contains(neighbor))
            {
                continue;
            }

            if (land.Contains(neighbor) || frontierSet.Contains(neighbor))
            {
                continue;
            }

            frontier.Add(neighbor);
            frontierSet.Add(neighbor);
        }
    }


    // Создаёт объект-префаб для каждой земельной клетки.
    private void CreateLandTiles(HashSet<Vector2Int> coordinates)
    {
        Vector2Int center = OffsetToAxial(
            (mapWidth - 1) / 2,
            (mapHeight - 1) / 2
        );

        foreach (Vector2Int coordinate in coordinates)
        {
            HexTile tile = Instantiate(tilePrefab, transform);

            // Размещаем карту вокруг объекта HexGrid.
            int qFromCenter = coordinate.x - center.x;
            int rFromCenter = coordinate.y - center.y;

            tile.transform.localPosition =
                AxialToLocalPosition(qFromCenter, rFromCenter);

            tile.Initialize(coordinate.x, coordinate.y, this);

            landTiles.Add(coordinate, tile);
            spawnedTiles.Add(tile);
        }
    }


    // Преобразует координаты сетки в координаты мира Unity.
    // Эта формула рассчитана на гексы вершиной вверх.
    private Vector3 AxialToLocalPosition(int q, int r)
    {
        float x = hexSize * Mathf.Sqrt(3f) * (q + r * 0.5f);
        float y = hexSize * 1.5f * r;

        return new Vector3(x, y, 0f);
    }


    // Переводит номер столбца и ряда в координаты гекса.
    private Vector2Int OffsetToAxial(int column, int row)
    {
        int q = column - (row - (row & 1)) / 2;
        int r = row;

        return new Vector2Int(q, r);
    }


    // Удаляет объекты предыдущей карты и очищает данные.
    private void ClearOldTiles()
    {
        foreach (HexTile tile in spawnedTiles)
        {
            if (tile != null)
            {
                Destroy(tile.gameObject);
            }
        }

        spawnedTiles.Clear();
        landTiles.Clear();
        selectedTile = null;
    }

    private readonly HashSet<HexTile> placementTiles =
    new HashSet<HexTile>();

    private UnitDefinition unitToPlace;
    private int placingOwnerId;

    public void BeginUnitPlacement(UnitDefinition definition, int ownerId)
    {
        if (definition == null)
        {
            return;
        }

        ClearSelectionVisuals();
        unitToPlace = definition;
        placingOwnerId = ownerId;
        placementTiles.Clear();

        foreach (HexTile tile in spawnedTiles)
        {
            if (!CanPlaceUnitOnTile(tile, ownerId))
            {
                continue;
            }

            placementTiles.Add(tile);
            tile.SetSelected(true);
            tile.SetDimmed(false);
        }

        foreach (HexTile tile in spawnedTiles)
        {
            if (!placementTiles.Contains(tile))
            {
                tile.SetDimmed(true);
            }
        }
    }

    public bool CanPlaceUnitOnTile(HexTile tile, int ownerId)
    {
        if (tile == null ||
            tile.UnitOnTile != null ||
            tile.BuildingOnTile != null)
        {
            return false;
        }

        // Любая своя клетка подходит.
        if (tile.OwnerId == ownerId)
        {
            return true;
        }

        // Чужие и нейтральные клетки допустимы только на границе
        // своей территории, то есть у них есть соседняя своя клетка.
        foreach (HexTile neighbor in GetNeighbors(tile))
        {
            if (neighbor.OwnerId == ownerId)
            {
                return true;
            }
        }

        return false;
    }
}