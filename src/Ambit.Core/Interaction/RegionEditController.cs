namespace Ambit;

/// <summary>
/// Manages the interaction state machine for editing regions, handles, decorations,
/// and cell grid painting. This class is fully testable without Avalonia, the consuming
/// control bridges pointer events from the UI framework into this controller.
/// It is a thin orchestrator: hit-testing lives in <see cref="HitTester"/>, shape creation in
/// <see cref="IDrawingTool"/> implementations, and gesture state in small session objects.
/// </summary>
public sealed partial class RegionEditController
{
    private readonly List<IEditableRegion> _regions = [];
    private readonly HashSet<(int Row, int Col)> _selectedCells = [];
    private readonly SelectionModel _selection = new();
    private readonly HitTester _hitTester = new();
    private readonly DragSession _drag = new();
    private DrawingSession? _drawing;
    private CellSelectionStroke? _paintStroke;
    private (int Row, int Col)? _hoveredCell;
    // Suppresses the background press that fires just before a double-tap commit.
    private bool _suppressNextBackgroundPress;
    private string? _activeDrawTypeId;
    private DrawingToolRegistry _drawingTools = new();
    private Func<IRegion, bool>? _isRegionVisible;

    /// <summary>
    /// Raised when the region collection is mutated and the host should persist the result.
    /// Only raised on commit (pointer release), never during intermediate drag moves.
    /// The event args say what changed so hosts can build undo/redo.
    /// </summary>
    public event EventHandler<RegionsChangedEventArgs>? RegionsChanged;

    /// <summary>
    /// Raised when transient render state (hover, selection, handle highlight) changes
    /// and the overlay should be redrawn.
    /// </summary>
    public event EventHandler? RenderStateChanged;

    /// <summary>
    /// Raised when the interaction state implies a different cursor.
    /// </summary>
    public event EventHandler<EditorCursor>? CursorChanged;

    /// <summary>
    /// Raised when the selected cell set changes during a paint stroke.
    /// </summary>
    public event EventHandler? CellsChanged;

    /// <summary>
    /// Gets the current state machine state.
    /// </summary>
    public RegionEditState State { get; private set; }

    /// <summary>
    /// Gets or sets the coordinate transform used to convert between control and normalized space.
    /// </summary>
    public ICoordinateTransform? CoordinateTransform { get; set; }

    /// <summary>
    /// Gets or sets the handle grab radius in control pixels for a mouse.
    /// </summary>
    public double HandleGrabRadiusPixels { get; set; } = 12.0;

    /// <summary>
    /// Gets or sets the handle grab radius in control pixels for touch input.
    /// </summary>
    public double HandleGrabRadiusTouchPixels { get; set; } = 22.0;

    /// <summary>
    /// Gets or sets the handle grab radius in control pixels for pen input.
    /// </summary>
    public double HandleGrabRadiusPenPixels { get; set; } = 16.0;

    /// <summary>
    /// Gets the pointing device used by the most recent pointer event. Renderers use it to draw larger handles for touch and pen.
    /// </summary>
    public PointerKind LastPointerKind { get; private set; } = PointerKind.Mouse;

    /// <summary>
    /// Gets or sets an optional predicate that decides which regions are visible. <see langword="null"/> shows everything.
    /// Hidden regions are skipped when drawing, hit-testing and selecting, but stay in <see cref="Regions"/> and in saved data.
    /// Setting the property counts as a change; call <see cref="InvalidateVisibility"/> when the predicate's answers change later.
    /// </summary>
    public Func<IRegion, bool>? IsRegionVisible
    {
        get => _isRegionVisible;
        set
        {
            _isRegionVisible = value;
            InvalidateVisibility();
        }
    }

    /// <summary>
    /// Re-applies <see cref="IsRegionVisible"/>: drops hidden regions from the selection and hover, then asks for a redraw.
    /// </summary>
    public void InvalidateVisibility()
    {
        _selection.Prune(IsVisibleId);
        if (HoveredRegionId is { } hovered && !IsVisibleId(hovered))
        {
            HoveredRegionId = null;
            HoveredHandleIndex = null;
        }

        OnRenderStateChanged();
    }

    /// <summary>
    /// Gets or sets the body hit-test tolerance in control pixels.
    /// Open paths use a slightly larger tolerance because they're thin and hard to grab.
    /// </summary>
    public double BodyHitTolerancePixels
    {
        get => _hitTester.BodyHitTolerancePixels;
        set => _hitTester.BodyHitTolerancePixels = value;
    }

    /// <summary>
    /// Gets or sets the default style used for newly drawn regions.
    /// Hosts can update this to make styling persistent across future drawings.
    /// </summary>
    public RegionStyle DefaultDrawStyle { get; set; } = RegionStyle.Default;

    /// <summary>
    /// Gets the identifier of the region currently under the pointer, if any.
    /// </summary>
    public Guid? HoveredRegionId { get; private set; }

    /// <summary>
    /// Gets the handle index currently under the pointer, if any.
    /// </summary>
    public int? HoveredHandleIndex { get; private set; }

    /// <summary>
    /// Gets the selected region identifiers in selection order; the last one is the primary selection.
    /// </summary>
    public IReadOnlyList<Guid> SelectedRegionIds => _selection.Ids;

    /// <summary>
    /// Gets or sets the primary (most recently selected) region identifier.
    /// Setting a value replaces the selection with that region; setting <see langword="null"/> clears it.
    /// </summary>
    public Guid? SelectedRegionId
    {
        get => _selection.Primary;
        set
        {
            if (value is { } id) Select(id);
            else ClearSelection();
        }
    }

    /// <summary>
    /// Gets the mutable selected cell set for grid interaction.
    /// </summary>
    public ISet<(int Row, int Col)> SelectedCells => _selectedCells;

    /// <summary>
    /// Gets the selected cells as a read-only set for rendering.
    /// </summary>
    public IReadOnlySet<(int Row, int Col)> SelectedCellsReadOnly => _selectedCells;

    /// <summary>
    /// Gets or sets the cell grid used for cell-paint interactions.
    /// </summary>
    public ICellGrid? CellGrid { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether cell-paint mode is active.
    /// When active, pointer presses on the grid background start a paint stroke
    /// instead of a region selection.
    /// </summary>
    public bool IsCellPaintMode { get; set; }

    /// <summary>
    /// Gets or sets an optional registry used to draw custom region types that have no registered <see cref="IDrawingTool"/>.
    /// Unknown <see cref="ActiveDrawTypeId"/> values are drawn through a <see cref="FactoryDrawingTool"/> over this registry.
    /// </summary>
    public IRegionTypeRegistry? RegionTypeRegistry { get; set; }

    /// <summary>
    /// Gets or sets the registry of drawing tools. Use <c>controller.DrawingTools.Register(tool)</c> to add custom tools.
    /// </summary>
    public DrawingToolRegistry DrawingTools
    {
        get => _drawingTools;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _drawingTools = value;
        }
    }

    /// <summary>
    /// Gets a value indicating whether drawing is currently enabled.
    /// </summary>
    public bool IsDrawingEnabled => ActiveDrawTypeId is not null;

    /// <summary>
    /// Enables drawing for the specified region type.
    /// </summary>
    /// <param name="typeId">The type identifier to draw.</param>
    public void EnableDrawing(string typeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(typeId);
        ActiveDrawTypeId = typeId;
    }

    /// <summary>
    /// Disables drawing and returns to selection mode.
    /// </summary>
    public void DisableDrawing() => ActiveDrawTypeId = null;

    /// <summary>
    /// Gets or sets the type identifier for new regions to draw.
    /// When non-null, pointer presses on the background start a new-region draw flow
    /// instead of deselecting. Set to <see langword="null"/> to disable draw mode.
    /// The identifier is resolved through <see cref="DrawingTools"/>, then <see cref="RegionTypeRegistry"/>.
    /// </summary>
    public string? ActiveDrawTypeId
    {
        get => _activeDrawTypeId;
        set
        {
            if (_activeDrawTypeId == value) return;
            _activeDrawTypeId = value;
            if (State == RegionEditState.DrawingNewRegion)
            {
                CancelActiveOperation();
            }
        }
    }

    /// <summary>
    /// Gets the current region collection.
    /// </summary>
    public IReadOnlyList<IEditableRegion> Regions => _regions;

    /// <summary>
    /// Gets the in-progress region being drawn, if any.
    /// This is exposed so the rendering layer can show a preview during drawing.
    /// </summary>
    public IEditableRegion? DrawingRegion => _drawing?.Draft;

    /// <summary>
    /// Replaces the current region collection and raises <see cref="RegionsChanged"/> with <see cref="RegionsChangeKind.Reset"/>.
    /// Selected ids that no longer exist are dropped.
    /// </summary>
    /// <param name="regions">The new region set.</param>
    public void SetRegions(IEnumerable<IEditableRegion> regions)
    {
        ArgumentNullException.ThrowIfNull(regions);
        _regions.Clear();
        _regions.AddRange(regions);
        InvalidateRegionLookup();
        _selection.Prune(id => FindRegion(id) is not null && IsVisibleId(id));
        // Snap loaded arrows to their targets (and detach dangling ones); Reset already tells the host everything changed.
        ResolveAttachments();
        _attachmentDirty.Clear();
        OnRegionsChanged(RegionsChangeKind.Reset);
    }

    /// <summary>
    /// Selects a region.
    /// </summary>
    /// <param name="id">The region identifier.</param>
    /// <param name="additive">When <see langword="true"/> the region is added to the selection and becomes primary.</param>
    public void Select(Guid id, bool additive = false)
    {
        if (!IsVisibleId(id)) return;
        if (SelectGroup(id, additive)) OnRenderStateChanged();
    }

    /// <summary>
    /// Adds the region to the selection, or removes it if already selected.
    /// </summary>
    /// <param name="id">The region identifier.</param>
    public void ToggleSelection(Guid id)
    {
        if (!IsVisibleId(id)) return;
        ToggleGroup(id);
        OnRenderStateChanged();
    }

    /// <summary>
    /// Clears the selection.
    /// </summary>
    public void ClearSelection()
    {
        if (_selection.Clear()) OnRenderStateChanged();
    }

    /// <summary>
    /// Builds a <see cref="RegionRenderState"/> snapshot reflecting the current transient state.
    /// </summary>
    /// <returns>The current render state.</returns>
    public RegionRenderState BuildRenderState()
    {
        return new RegionRenderState
        {
            HoveredRegionId = HoveredRegionId,
            SelectedRegionId = SelectedRegionId,
            SelectedRegionIds = _selection.Ids.Count > 0 ? _selection.Ids.ToArray() : null,
            HoveredHandleIndex = HoveredHandleIndex,
            MarqueeBounds = MarqueeBounds,
            HoveredCell = _hoveredCell,
            SelectedCells = _selectedCells.Count > 0 ? new HashSet<(int, int)>(_selectedCells) : null,
            LastPointerKind = LastPointerKind,
            HandleScale = GetHandleScale(LastPointerKind),
        };
    }

    /// <summary>
    /// Performs a priority-ordered hit test at the specified control-space point.
    /// Priority: interactive decorations, handles, region bodies, background.
    /// </summary>
    /// <param name="controlPoint">The point in control-pixel space.</param>
    /// <param name="kind">The pointing device, which selects the handle grab radius.</param>
    /// <returns>The hit test result.</returns>
    public HitTestResult HitTest(ControlPoint controlPoint, PointerKind kind = PointerKind.Mouse)
    {
        var transform = CoordinateTransform;
        if (transform is null)
        {
            return HitTestResult.Background();
        }

        return _hitTester.HitTest(_regions, transform, controlPoint, GetGrabRadius(kind), _isRegionVisible);
    }

    /// <summary>
    /// Processes a pointer-pressed event at the specified control-space point.
    /// </summary>
    /// <param name="controlPoint">The pressed point in control-pixel space.</param>
    /// <param name="kind">The pointing device.</param>
    /// <param name="modifiers">Keyboard modifiers held; Shift or Ctrl makes a click on a body toggle it and a marquee additive.</param>
    public void OnPointerPressed(ControlPoint controlPoint, PointerKind kind = PointerKind.Mouse, InputModifiers modifiers = InputModifiers.None)
    {
        TrackPointerKind(kind);
        var transform = CoordinateTransform;
        if (transform is null)
        {
            return;
        }

        var normalizedPoint = transform.ToNormalizedSpace(controlPoint);

        if (_drawing is not null || ActiveDrawTypeId is not null || (IsCellPaintMode && CellGrid is not null))
        {
            HandleBackgroundPress(normalizedPoint);
            return;
        }

        var hit = HitTest(controlPoint, kind);

        switch (hit.Kind)
        {
            case HitTestKind.Decoration:
                HandleDecorationPress(hit);
                break;

            case HitTestKind.Handle:
                SelectCore(hit.Region!.Id);
                _drag.BeginHandle(hit.Region, hit.HandleIndex!.Value, normalizedPoint);
                _dragAttachments = null;
                State = RegionEditState.DraggingHandle;
                OnRenderStateChanged();
                break;

            case HitTestKind.Body:
                if (IsToggleModifier(modifiers))
                {
                    ToggleGroup(hit.Region!.Id);
                    OnRenderStateChanged();
                    break;
                }

                // Pressing an already-selected body keeps the multi-selection so all of it moves together.
                if (!_selection.Contains(hit.Region!.Id)) SelectCore(hit.Region.Id);
                _drag.BeginBody(_regions.Where(r => _selection.Contains(r.Id)), normalizedPoint);
                _dragAttachments = null;
                State = RegionEditState.DraggingRegion;
                OnCursorChanged(EditorCursor.SizeAll);
                OnRenderStateChanged();
                break;

            case HitTestKind.Background:
                if (_suppressNextBackgroundPress)
                {
                    _suppressNextBackgroundPress = false;
                    break;
                }

                BeginMarquee(controlPoint, normalizedPoint, modifiers);
                break;
        }
    }

    /// <summary>
    /// Processes a pointer-moved event at the specified control-space point.
    /// </summary>
    /// <param name="controlPoint">The current pointer position in control-pixel space.</param>
    /// <param name="kind">The pointing device.</param>
    public void OnPointerMoved(ControlPoint controlPoint, PointerKind kind = PointerKind.Mouse)
    {
        TrackPointerKind(kind);
        var transform = CoordinateTransform;
        if (transform is null)
        {
            return;
        }

        var normalizedPoint = transform.ToNormalizedSpace(controlPoint);

        // A marquee starts as a plain background press and only becomes MarqueeSelecting once the pointer drags.
        if (_marqueeActive)
        {
            UpdateMarquee(controlPoint, normalizedPoint);
            return;
        }

        switch (State)
        {
            case RegionEditState.DraggingHandle:
            case RegionEditState.DraggingRegion:
                _drag.Update(normalizedPoint);
                ResolveDragAttachments();
                OnRenderStateChanged();
                break;

            case RegionEditState.DrawingNewRegion:
                _drawing?.Update(normalizedPoint);
                OnRenderStateChanged();
                break;

            case RegionEditState.PaintingCells:
                UpdateCellPaint(normalizedPoint);
                break;

            default:
                UpdateHover(controlPoint, kind);
                break;
        }
    }

    /// <summary>
    /// Processes a pointer-released event at the specified control-space point.
    /// </summary>
    /// <param name="controlPoint">The release position in control-pixel space.</param>
    /// <param name="kind">The pointing device.</param>
    public void OnPointerReleased(ControlPoint controlPoint, PointerKind kind = PointerKind.Mouse)
    {
        TrackPointerKind(kind);
        if (_marqueeActive) CommitMarquee(controlPoint);
        switch (State)
        {
            case RegionEditState.DraggingHandle:
            case RegionEditState.DraggingRegion:
                CommitDrag(controlPoint);
                break;

            case RegionEditState.DrawingNewRegion:
                // Click-vertices shapes stay in draw mode after each click; drag shapes commit on release.
                if (_drawing?.Tool.Gesture == DrawingGesture.ClickVertices)
                {
                    return;
                }

                CommitDrawing();
                break;

            case RegionEditState.PaintingCells:
                _paintStroke = null;
                State = RegionEditState.Idle;
                OnCellsChanged();
                break;
        }

        UpdateHover(controlPoint, kind);
    }

    /// <summary>
    /// Processes a pointer-double-tapped event. Commits an in-progress click-vertices draw.
    /// </summary>
    /// <param name="controlPoint">The double-tap position in control-pixel space.</param>
    /// <param name="kind">The pointing device.</param>
    public void OnPointerDoubleTapped(ControlPoint controlPoint, PointerKind kind = PointerKind.Mouse)
    {
        TrackPointerKind(kind);
        if (TryRequestTextEditAt(controlPoint, kind)) return;
        if (_drawing?.Tool.Gesture != DrawingGesture.ClickVertices) return;

        CommitDrawing();
        // The press that belongs to this double-tap already fired; swallow its twin if it arrives late.
        _suppressNextBackgroundPress = true;
        UpdateHover(controlPoint, kind);
    }

    /// <summary>
    /// Commits the in-progress drawing, if any, as if the user had finished the gesture
    /// (for example when Enter is pressed while placing polygon vertices).
    /// Does nothing when the draft is invalid or too small.
    /// </summary>
    public void CommitDrawing()
    {
        var session = _drawing;
        if (session is null) return;

        _drawing = null;
        _suppressNextBackgroundPress = false;
        State = RegionEditState.Idle;

        var region = session.Finish(CoordinateTransform);
        if (region is not null)
        {
            if (region is IAttachingRegion attaching && session.AttachTargetId is { } targetId)
            {
                attaching.TailAttachedRegionId = targetId;
            }

            _regions.Add(region);
            InvalidateRegionLookup();
            // The Added event covers the new region, so its snap doesn't need a separate Modified.
            ResolveAttachments();
            _attachmentDirty.Clear();
            _selection.Select(region.Id, additive: false);
            OnRegionsChanged(RegionsChangeKind.Added, region.Id);
        }

        OnRenderStateChanged();
    }

    /// <summary>
    /// Deletes all selected regions.
    /// </summary>
    /// <returns><see langword="true"/> if at least one region was deleted; otherwise <see langword="false"/>.</returns>
    public bool DeleteSelected()
    {
        var ids = _selection.Ids.ToArray();
        if (ids.Length == 0) return false;

        var set = new HashSet<Guid>(ids);
        // Deleting any member of a group deletes the whole group (hidden members too).
        var groups = _regions.Where(r => set.Contains(r.Id) && r.GroupId is not null).Select(r => r.GroupId).ToHashSet();
        foreach (var region in _regions)
        {
            if (region.GroupId is not null && groups.Contains(region.GroupId)) set.Add(region.Id);
        }

        var removed = _regions.Where(r => set.Contains(r.Id)).Select(r => r.Id).ToArray();
        _regions.RemoveAll(r => set.Contains(r.Id));
        InvalidateRegionLookup();
        _selection.Clear();
        if (removed.Length == 0) return false;

        var detached = DetachFrom(set);

        HoveredRegionId = null;
        HoveredHandleIndex = null;
        State = RegionEditState.Idle;
        // Ordering: Removed first, then (only if any arrow lost its target) Modified for the detached arrows,
        // both before RenderStateChanged. Hosts building undo see the delete, then the arrows' detach.
        InBatch(() =>
        {
            OnRegionsChanged(RegionsChangeKind.Removed, removed);
            if (detached.Length > 0) OnRegionsChanged(RegionsChangeKind.Modified, detached);
        });
        OnRenderStateChanged();
        return true;
    }

    /// <summary>
    /// Cancels any in-progress drag, draw, or paint operation and resets state to idle.
    /// </summary>
    public void CancelActiveOperation()
    {
        _drag.Clear();
        _dragAttachments = null;
        _drawing = null;
        _paintStroke = null;
        ClearMarquee();
        _suppressNextBackgroundPress = false;
        State = RegionEditState.Idle;
        HoveredRegionId = null;
        HoveredHandleIndex = null;
        OnCursorChanged(EditorCursor.Default);
        OnRenderStateChanged();
    }

    /// <summary>
    /// Resolves the appropriate cursor for a given handle kind.
    /// </summary>
    /// <param name="handleKind">The handle kind string.</param>
    /// <param name="handleIndex">The handle index, used to determine corner diagonal for rect-style handles.</param>
    /// <returns>The cursor.</returns>
    public static EditorCursor ResolveCursorForHandle(string handleKind, int handleIndex)
    {
        return handleKind switch
        {
            "corner" => handleIndex switch
            {
                0 or 2 => EditorCursor.SizeNorthwestSoutheast,
                1 or 3 => EditorCursor.SizeNortheastSouthwest,
                _ => EditorCursor.SizeAll,
            },
            "vertex" => EditorCursor.Cross,
            // Custom handle kinds fall through to SizeAll.
            _ => EditorCursor.SizeAll,
        };
    }

    private double GetGrabRadius(PointerKind kind) => kind switch
    {
        PointerKind.Touch => HandleGrabRadiusTouchPixels,
        PointerKind.Pen => HandleGrabRadiusPenPixels,
        _ => HandleGrabRadiusPixels,
    };

    private bool IsVisibleId(Guid id)
    {
        var filter = _isRegionVisible;
        if (filter is null) return true;
        var region = FindRegion(id);
        return region is null || filter(region);
    }

    // Handles are drawn bigger for touch and pen so they roughly match the grab target.
    private double GetHandleScale(PointerKind kind) =>
        HandleGrabRadiusPixels > 0 ? Math.Clamp(GetGrabRadius(kind) / HandleGrabRadiusPixels, 1.0, 2.0) : 1.0;

    private void TrackPointerKind(PointerKind kind)
    {
        if (kind == LastPointerKind) return;
        LastPointerKind = kind;
        OnRenderStateChanged();
    }

    private void SelectCore(Guid id) => SelectGroup(id, additive: false);

    private void HandleDecorationPress(HitTestResult hit)
    {
        // Toggle decoration immediately on click, no drag needed.
        if (hit.Decoration is IToggleDecoration toggle)
        {
            toggle.Toggle();
        }

        SelectCore(hit.Region!.Id);
        OnRegionsChanged(RegionsChangeKind.Modified, hit.Region.Id);
        OnRenderStateChanged();
    }

    private void HandleBackgroundPress(NormalizedPoint normalizedPoint)
    {
        // Cell paint mode takes priority over draw mode.
        if (IsCellPaintMode && CellGrid is not null)
        {
            _paintStroke = new CellSelectionStroke(CellGrid, _selectedCells, normalizedPoint);
            State = RegionEditState.PaintingCells;
            OnRenderStateChanged();
            return;
        }

        // Suppress duplicate press fired as part of a double-tap commit gesture.
        if (_suppressNextBackgroundPress)
        {
            _suppressNextBackgroundPress = false;
            return;
        }

        if (ActiveDrawTypeId is not null)
        {
            BeginDrawing(normalizedPoint);
            return;
        }

        // Clicking on background deselects.
        ClearSelection();
    }

    private void BeginDrawing(NormalizedPoint normalizedPoint)
    {
        if (_drawing is { Tool.Gesture: DrawingGesture.ClickVertices } active)
        {
            active.AddVertex(normalizedPoint);
            OnRenderStateChanged();
            return;
        }

        var tool = DrawingTools.Resolve(ActiveDrawTypeId!, RegionTypeRegistry);
        if (tool is null) return;

        var session = new DrawingSession(tool, DefaultDrawStyle, normalizedPoint);
        if (session.Draft is null) return;

        // A drag that starts on another region's body attaches an arrow tail to it when the shape supports that.
        if (tool.Gesture == DrawingGesture.DragBox && session.Draft is IAttachingRegion)
        {
            session.AttachTargetId = FindAttachTarget(normalizedPoint, exclude: null)?.Id;
        }

        _drawing = session;
        if (tool.Gesture == DrawingGesture.SingleClick)
        {
            CommitDrawing();
            return;
        }

        State = RegionEditState.DrawingNewRegion;
        OnCursorChanged(EditorCursor.Cross);
        OnRenderStateChanged();
    }

    private void UpdateCellPaint(NormalizedPoint normalizedPoint)
    {
        if (_paintStroke is not null && _paintStroke.Visit(normalizedPoint))
        {
            _hoveredCell = CellGrid?.HitTestCell(normalizedPoint);
            OnCellsChanged();
            OnRenderStateChanged();
        }
    }

    private void CommitDrag(ControlPoint releasePoint)
    {
        var moved = _drag.Moved;
        var tailDragged = moved && _drag.IsHandleDrag && _drag.HandleIndex == 0 ? _drag.Targets[0] as IAttachingRegion : null;
        var ids = _drag.Targets.Select(r => r.Id).ToArray();
        _drag.Clear();
        _dragAttachments = null;
        State = RegionEditState.Idle;

        if (tailDragged is not null && CoordinateTransform is { } transform)
        {
            // Dropping the tail on another region's body attaches it there; dropping it anywhere else detaches it.
            tailDragged.TailAttachedRegionId = FindAttachTarget(transform.ToNormalizedSpace(releasePoint), tailDragged.Id)?.Id;
        }

        ResolveAttachments();
        var snapped = TakeAttachmentChanges();
        if (moved) OnRegionsChanged(RegionsChangeKind.Modified, ids.Union(snapped).ToArray());
        else if (snapped.Length > 0) OnRegionsChanged(RegionsChangeKind.Modified, snapped);
    }

    private void UpdateHover(ControlPoint controlPoint, PointerKind kind)
    {
        if (_drawing is not null || ActiveDrawTypeId is not null || (IsCellPaintMode && CellGrid is not null))
        {
            var prevHover = HoveredRegionId;
            HoveredRegionId = null;
            HoveredHandleIndex = null;
            if (IsCellPaintMode && CellGrid is not null && CoordinateTransform is not null)
            {
                var cell = CellGrid.HitTestCell(CoordinateTransform.ToNormalizedSpace(controlPoint));
                if (_hoveredCell != cell)
                {
                    _hoveredCell = cell;
                    OnRenderStateChanged();
                }
            }
            else if (_hoveredCell is not null)
            {
                _hoveredCell = null;
                OnRenderStateChanged();
            }

            if (prevHover is not null) OnRenderStateChanged();
            OnCursorChanged(EditorCursor.Cross);
            return;
        }

        if (_hoveredCell is not null)
        {
            _hoveredCell = null;
            OnRenderStateChanged();
        }

        var hit = HitTest(controlPoint, kind);
        var previousHoveredRegionId = HoveredRegionId;
        var previousHoveredHandleIndex = HoveredHandleIndex;

        switch (hit.Kind)
        {
            case HitTestKind.Decoration:
                HoveredRegionId = hit.Region!.Id;
                HoveredHandleIndex = null;
                State = RegionEditState.Hover;
                OnCursorChanged(EditorCursor.Hand);
                break;

            case HitTestKind.Handle:
                HoveredRegionId = hit.Region!.Id;
                HoveredHandleIndex = hit.HandleIndex;
                State = RegionEditState.Hover;
                var handle = hit.Region.GetHandles().FirstOrDefault(h => h.Index == hit.HandleIndex);
                OnCursorChanged(ResolveCursorForHandle(handle.HandleKind, handle.Index));
                break;

            case HitTestKind.Body:
                HoveredRegionId = hit.Region!.Id;
                HoveredHandleIndex = null;
                State = RegionEditState.Hover;
                OnCursorChanged(EditorCursor.SizeAll);
                break;

            default:
                HoveredRegionId = null;
                HoveredHandleIndex = null;
                State = RegionEditState.Idle;
                OnCursorChanged(EditorCursor.Default);
                break;
        }

        if (HoveredRegionId != previousHoveredRegionId || HoveredHandleIndex != previousHoveredHandleIndex)
        {
            OnRenderStateChanged();
        }
    }

    private void OnRegionsChanged(RegionsChangeKind kind, params Guid[] ids)
    {
        ApplyTextLayoutContext();
        RegionsChanged?.Invoke(this, new RegionsChangedEventArgs(kind, ids));
        AfterRegionsChanged(kind, ids);
    }

    private void OnRenderStateChanged() => RenderStateChanged?.Invoke(this, EventArgs.Empty);

    private void OnCursorChanged(EditorCursor cursor) => CursorChanged?.Invoke(this, cursor);

    private void OnCellsChanged() => CellsChanged?.Invoke(this, EventArgs.Empty);
}
