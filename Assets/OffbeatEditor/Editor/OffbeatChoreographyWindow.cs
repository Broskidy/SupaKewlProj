using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

public class OffbeatChoreographyWindow : EditorWindow
{
    private OffbeatStage stage;
    private OffbeatAttack selectedAttack;
    private int selectedPoint = -1;

    private Rect viewportRect;
    private Rect arenaRect;
    private float pixelsPerUnit;

    private const float ArenaMinX = -6f;
    private const float ArenaMaxX = 6f;
    private const float ArenaMinY = -3.5f;
    private const float ArenaMaxY = 3.5f;

    private bool draggingAttack;
    private bool draggingPoint;
    private bool resizingAttack;

    private Vector2 dragOffset;
    private Vector2 resizeStart;
    private Vector2 originalSize;

    [MenuItem("Offbeat/Choreography Editor")]
    public static void Open()
    {
        GetWindow<OffbeatChoreographyWindow>("Offbeat Editor");
    }

    private void OnGUI()
    {
        DrawToolbar();

        if (stage == null)
        {
            EditorGUILayout.HelpBox(
                "Select or create a Battle Stage.",
                MessageType.Info);
            return;
        }

        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("Add Block"))
            AddAttack(OffbeatAttackType.DirectionalBlock);

        if (GUILayout.Button("Add Circle"))
            AddAttack(OffbeatAttackType.Circle);

        if (GUILayout.Button("Add Arrow"))
            AddAttack(OffbeatAttackType.Arrow);

        if (GUILayout.Button("Add Slider"))
            AddAttack(OffbeatAttackType.Slider);

        EditorGUILayout.EndHorizontal();

        DrawArena();
        DrawTimeline();
        DrawInspector();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        stage = (OffbeatStage)EditorGUILayout.ObjectField(
            stage, typeof(OffbeatStage), false,
            GUILayout.Width(230));

        if (GUILayout.Button("New Stage", EditorStyles.toolbarButton))
            CreateStage();

        if (GUILayout.Button("Save", EditorStyles.toolbarButton))
            SaveStage();

        if (GUILayout.Button("Duplicate", EditorStyles.toolbarButton))
            DuplicateStage();

        EditorGUILayout.EndHorizontal();
    }

    private void CreateStage()
    {
        string path = EditorUtility.SaveFilePanelInProject(
            "Create Stage", "New Stage", "asset", "");

        if (string.IsNullOrEmpty(path))
            return;

        stage = CreateInstance<OffbeatStage>();
        stage.stageName = "New Stage";

        AssetDatabase.CreateAsset(stage, path);
        SaveStage();
    }

    private void DuplicateStage()
    {
        if (stage == null)
            return;

        string path = EditorUtility.SaveFilePanelInProject(
            "Duplicate Stage", stage.stageName + " Copy", "asset", "");

        if (string.IsNullOrEmpty(path))
            return;

        OffbeatStage copy = Instantiate(stage);
        copy.stageName += " Copy";

        AssetDatabase.CreateAsset(copy, path);

        stage = copy;
        selectedAttack = null;

        SaveStage();
    }

    private void SaveStage()
    {
        if (stage == null)
            return;

        EditorUtility.SetDirty(stage);
        AssetDatabase.SaveAssets();
    }

    private void AddAttack(OffbeatAttackType type)
    {
        OffbeatAttack attack = new OffbeatAttack
        {
            attackName = "New " + type,
            attackType = type,
            startTime = 0,
            duration = 2,
            position = Vector2.zero,
            size = Vector2.one,
            visibleOutsideArena = false,
            movementType = OffbeatMovementType.Stationary,
            movementSpeed = 3,
            movementStartDelay = 0,
            rotationType = OffbeatRotationType.None,
            rotationSpeed = 180,
            rotateDuringDelay = true,
            rotateDuringMovement = true
        };

        if (type == OffbeatAttackType.Circle)
        {
            attack.circleRadius = 1.04f;
            attack.size = new Vector2(2.083f, 2.083f);
        }

        if (type == OffbeatAttackType.Slider)
        {
            // The slider track runs through the Straight Path points.
            attack.size = new Vector2(1.5f, 1.5f);
            attack.circleRadius = 0.75f;
            attack.movementType = OffbeatMovementType.Straight;
            attack.movementStartDelay = 1.2f;
            attack.movementSpeed = 3.5f;
            attack.straightPath = new List<Vector2>
            {
                Vector2.zero,
                new Vector2(4f, 0f)
            };
        }

        if (type == OffbeatAttackType.DirectionalBlock)
        {
            attack.safeSide = OffbeatBlockSide.Bottom;
            attack.size = new Vector2(1.25f, 1.25f);
        }

        if (type == OffbeatAttackType.Arrow)
        {
            attack.size = new Vector2(1.042f, 1.042f);

            attack.path = new List<BezierPoint>
            {
                new BezierPoint(),
                new BezierPoint()
            };

            attack.path[0].position = Vector2.zero;
            attack.path[1].position = new Vector2(4, 0);
            attack.movementType = OffbeatMovementType.BezierSpline;
        }

        stage.attacks.Add(attack);
        selectedAttack = attack;
        selectedPoint = -1;

        SaveStage();
    }

    // The actual starting position of the attack.
    private Vector2 GetAttackPosition(OffbeatAttack attack)
    {
        return attack.position +
            OffbeatPathUtility.GetStartOffset(attack);
    }

    // ---- Editable path points (spline points, or straight points) ----

    private int EditablePointCount(OffbeatAttack attack)
    {
        if (attack.movementType ==
            OffbeatMovementType.BezierSpline)
            return attack.path == null ? 0 : attack.path.Count;

        if (attack.movementType == OffbeatMovementType.Straight)
        {
            EnsureStraightPath(attack);

            // When bouncing, only the start and the aim point matter.
            return attack.bounceOffWalls
                ? Mathf.Min(2, attack.straightPath.Count)
                : attack.straightPath.Count;
        }

        return 0;
    }

    private Vector2 GetEditablePoint(OffbeatAttack attack, int index)
    {
        if (attack.movementType == OffbeatMovementType.Straight)
            return attack.straightPath[index];

        return attack.path[index].position;
    }

    private void SetEditablePoint(
        OffbeatAttack attack, int index, Vector2 relative)
    {
        if (attack.movementType == OffbeatMovementType.Straight)
            attack.straightPath[index] = relative;
        else
            attack.path[index].position = relative;
    }

    // Straight attacks always need at least a start and a second point.
    private void EnsureStraightPath(OffbeatAttack attack)
    {
        if (attack.straightPath == null)
            attack.straightPath = new List<Vector2>();

        if (attack.straightPath.Count == 0)
            attack.straightPath.Add(Vector2.zero);

        if (attack.straightPath.Count == 1)
            attack.straightPath.Add(
                attack.straightPath[0] + new Vector2(4f, 0f));
    }

    // Convert world coordinates into editor screen coordinates.
    private Vector2 WorldToCanvas(Vector2 world)
    {
        return new Vector2(
            arenaRect.center.x + world.x * pixelsPerUnit,
            arenaRect.center.y - world.y * pixelsPerUnit);
    }

    private Vector2 CanvasToWorld(Vector2 canvas)
    {
        return new Vector2(
            (canvas.x - arenaRect.center.x) / pixelsPerUnit,
            (arenaRect.center.y - canvas.y) / pixelsPerUnit);
    }

    private void DrawArena()
    {
        EditorGUILayout.LabelField(
            "Arena Editor", EditorStyles.boldLabel);

        viewportRect = GUILayoutUtility.GetRect(
            700, 320, GUILayout.ExpandWidth(true));

        EditorGUI.DrawRect(
            viewportRect, new Color(0.10f, 0.10f, 0.12f));

        float availableWidth = viewportRect.width - 40;
        float availableHeight = viewportRect.height - 40;

        // Preserve the actual 12:7 world-space aspect ratio.
        pixelsPerUnit = Mathf.Min(
            availableWidth / 12f,
            availableHeight / 7f);

        float arenaWidth = 12f * pixelsPerUnit;
        float arenaHeight = 7f * pixelsPerUnit;

        arenaRect = new Rect(
            viewportRect.center.x - arenaWidth / 2,
            viewportRect.center.y - arenaHeight / 2,
            arenaWidth,
            arenaHeight);

        Handles.BeginGUI();

        // Background grid.
        Handles.color = new Color(1, 1, 1, 0.08f);

        for (float x = arenaRect.x;
             x <= arenaRect.xMax; x += pixelsPerUnit)
        {
            Handles.DrawLine(
                new Vector3(x, viewportRect.y),
                new Vector3(x, viewportRect.yMax));
        }

        for (float y = arenaRect.y;
             y <= arenaRect.yMax; y += pixelsPerUnit)
        {
            Handles.DrawLine(
                new Vector3(viewportRect.x, y),
                new Vector3(viewportRect.xMax, y));
        }

        // Exact battle arena dimensions.
        Handles.color = Color.white;

        Handles.DrawSolidRectangleWithOutline(
            arenaRect,
            Color.clear,
            Color.white);

        foreach (OffbeatAttack attack in stage.attacks)
            DrawAttack(attack);

        if (selectedAttack != null)
            DrawSelectedSpline();

        Handles.EndGUI();

        HandleArenaInput();
    }

    private void DrawAttack(OffbeatAttack attack)
    {
        Vector2 center = WorldToCanvas(
            GetAttackPosition(attack));

        Vector2 size = attack.size * pixelsPerUnit;

        Rect rect = new Rect(
            center.x - size.x / 2,
            center.y - size.y / 2,
            size.x,
            size.y);

        Color colour = attack.attackType switch
        {
            OffbeatAttackType.Circle => Color.cyan,
            OffbeatAttackType.Arrow => Color.yellow,
            _ => Color.red
        };

        if (attack == selectedAttack)
            colour = Color.white;

        Handles.color = colour;

        Handles.DrawSolidRectangleWithOutline(
            rect,
            new Color(colour.r, colour.g, colour.b, 0.25f),
            colour);

        GUI.Label(
            new Rect(rect.x, rect.y - 18, 150, 18),
            attack.attackName);

        if (attack == selectedAttack)
        {
            EditorGUI.DrawRect(
                new Rect(rect.xMax - 7, rect.yMax - 7, 14, 14),
                Color.white);
        }
    }

    private void DrawStraightPath()
    {
        EnsureStraightPath(selectedAttack);

        List<Vector2> preview = OffbeatPathUtility.BuildStraightPath(
            selectedAttack,
            new Vector2(ArenaMinX, ArenaMinY),
            new Vector2(ArenaMaxX, ArenaMaxY),
            1.5f);

        // Straight segments only - no curve.
        Handles.color = selectedAttack.bounceOffWalls
            ? new Color(1f, 0.6f, 0.1f)
            : Color.yellow;

        for (int i = 1; i < preview.Count; i++)
        {
            Handles.DrawLine(
                WorldToCanvas(selectedAttack.position + preview[i - 1]),
                WorldToCanvas(selectedAttack.position + preview[i]));
        }

        // Mark each place the attack bounces off a wall.
        if (selectedAttack.bounceOffWalls)
        {
            Handles.color = Color.cyan;

            for (int i = 1; i < preview.Count - 1; i++)
            {
                Handles.DrawSolidDisc(
                    WorldToCanvas(selectedAttack.position + preview[i]),
                    Vector3.forward,
                    4);
            }
        }

        int count = EditablePointCount(selectedAttack);

        for (int i = 0; i < count; i++)
        {
            Vector2 position = WorldToCanvas(
                selectedAttack.position + GetEditablePoint(selectedAttack, i));

            Handles.color = i == selectedPoint
                ? Color.white
                : Color.green;

            Handles.DrawSolidDisc(
                position,
                Vector3.forward,
                selectedPoint == i ? 7 : 6);
        }
    }

    private void DrawSelectedSpline()
    {
        if (selectedAttack.movementType ==
            OffbeatMovementType.Straight)
        {
            DrawStraightPath();
            return;
        }

        if (selectedAttack.movementType !=
            OffbeatMovementType.BezierSpline)
            return;

        List<BezierPoint> points = selectedAttack.path;

        if (points == null || points.Count < 2)
            return;

        Handles.color = Color.yellow;

        Vector2 previous = WorldToCanvas(
            selectedAttack.position +
            EvaluateSpline(points, 0));

        int samples = (points.Count - 1) * 30;

        for (int i = 1; i <= samples; i++)
        {
            float t = i / (float)samples;

            Vector2 current = WorldToCanvas(
                selectedAttack.position +
                EvaluateSpline(points, t));

            Handles.DrawLine(previous, current);
            previous = current;
        }

        for (int i = 0; i < points.Count; i++)
        {
            Vector2 position = WorldToCanvas(
                selectedAttack.position + points[i].position);

            Handles.color = i == selectedPoint
                ? Color.white
                : Color.green;

            Handles.DrawSolidDisc(
                position,
                Vector3.forward,
                selectedPoint == i ? 7 : 6);
        }
    }

    private Vector2 EvaluateSpline(
        List<BezierPoint> points, float t)
    {
        if (points == null || points.Count == 0)
            return Vector2.zero;

        if (points.Count == 1)
            return points[0].position;

        t = Mathf.Clamp01(t);

        float scaled = t * (points.Count - 1);

        int segment = Mathf.Min(
            Mathf.FloorToInt(scaled),
            points.Count - 2);

        float localT = scaled - segment;

        Vector2 p0 =
            points[Mathf.Max(0, segment - 1)].position;

        Vector2 p1 = points[segment].position;
        Vector2 p2 = points[segment + 1].position;

        Vector2 p3 =
            points[Mathf.Min(points.Count - 1, segment + 2)]
            .position;

        float t2 = localT * localT;
        float t3 = t2 * localT;

        return 0.5f * (
            2f * p1 +
            (-p0 + p2) * localT +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    private void HandleArenaInput()
    {
        Event e = Event.current;

        if (e.type == EventType.MouseDown && e.button == 0)
        {
            if (!viewportRect.Contains(e.mousePosition))
                return;

            // Select and drag spline points.
            if (selectedAttack != null)
            {
                int pointCount = EditablePointCount(selectedAttack);

                for (int i = 0; i < pointCount; i++)
                {
                    Vector2 point = WorldToCanvas(
                        selectedAttack.position +
                        GetEditablePoint(selectedAttack, i));

                    if (Vector2.Distance(
                        point, e.mousePosition) < 12)
                    {
                        selectedPoint = i;
                        draggingPoint = true;

                        e.Use();
                        return;
                    }
                }
            }

            // Select and drag attack bodies.
            foreach (OffbeatAttack attack in stage.attacks)
            {
                Vector2 center = WorldToCanvas(
                    GetAttackPosition(attack));

                Vector2 size = attack.size * pixelsPerUnit;

                Rect rect = new Rect(
                    center.x - size.x / 2,
                    center.y - size.y / 2,
                    size.x,
                    size.y);

                Rect resize = new Rect(
                    rect.xMax - 10,
                    rect.yMax - 10,
                    20,
                    20);

                if (resize.Contains(e.mousePosition))
                {
                    selectedAttack = attack;
                    selectedPoint = -1;

                    resizingAttack = true;
                    resizeStart = e.mousePosition;
                    originalSize = attack.size;

                    e.Use();
                    return;
                }

                if (rect.Contains(e.mousePosition))
                {
                    selectedAttack = attack;
                    selectedPoint = -1;

                    draggingAttack = true;

                    dragOffset = GetAttackPosition(attack) -
                        CanvasToWorld(e.mousePosition);

                    e.Use();
                    return;
                }
            }

            selectedAttack = null;
            selectedPoint = -1;

            e.Use();
        }

        if (e.type == EventType.MouseDrag)
        {
            if (draggingAttack && selectedAttack != null)
            {
                Vector2 newPosition =
                    CanvasToWorld(e.mousePosition) + dragOffset;

                selectedAttack.position = newPosition -
                    OffbeatPathUtility.GetStartOffset(selectedAttack);

                SaveStage();
                Repaint();
                e.Use();
            }

            if (draggingPoint &&
                selectedAttack != null &&
                selectedPoint >= 0 &&
                selectedPoint < EditablePointCount(selectedAttack))
            {
                Vector2 world = CanvasToWorld(e.mousePosition);

                SetEditablePoint(
                    selectedAttack,
                    selectedPoint,
                    world - selectedAttack.position);

                SaveStage();
                Repaint();
                e.Use();
            }

            if (resizingAttack && selectedAttack != null)
            {
                Vector2 delta =
                    (e.mousePosition - resizeStart) /
                    pixelsPerUnit;

                selectedAttack.size = new Vector2(
                    Mathf.Max(0.1f, originalSize.x + delta.x),
                    Mathf.Max(0.1f, originalSize.y - delta.y));

                SaveStage();
                Repaint();
                e.Use();
            }
        }

        if (e.type == EventType.MouseUp)
        {
            draggingAttack = false;
            draggingPoint = false;
            resizingAttack = false;
        }
    }

    private void DrawTimeline()
    {
        EditorGUILayout.LabelField(
            "Timeline", EditorStyles.boldLabel);

        Rect rect = GUILayoutUtility.GetRect(
            100, 100, GUILayout.ExpandWidth(true));

        EditorGUI.DrawRect(
            rect, new Color(0.12f, 0.12f, 0.14f));

        float length = Mathf.Max(1, stage.stageLength);

        for (int i = 0; i <= 10; i++)
        {
            float x = rect.x + rect.width * i / 10f;

            Handles.color = new Color(1, 1, 1, 0.2f);

            Handles.DrawLine(
                new Vector3(x, rect.y),
                new Vector3(x, rect.yMax));

            GUI.Label(
                new Rect(x + 2, rect.y + 2, 40, 18),
                (length * i / 10f).ToString("0"));
        }

        foreach (OffbeatAttack attack in stage.attacks)
        {
            float x = rect.x +
                attack.startTime / length * rect.width;

            float width = Mathf.Max(
                8, attack.duration / length * rect.width);

            Rect eventRect = new Rect(
                x, rect.y + 28, width, 25);

            EditorGUI.DrawRect(
                eventRect,
                attack == selectedAttack ? Color.white : Color.red);

            GUI.Label(eventRect, attack.attackName);

            if (Event.current.type == EventType.MouseDown &&
                eventRect.Contains(Event.current.mousePosition))
            {
                selectedAttack = attack;
                selectedPoint = -1;

                Event.current.Use();
            }
        }
    }

    private void DrawInspector()
    {
        EditorGUILayout.LabelField(
            "Selected Attack", EditorStyles.boldLabel);

        if (selectedAttack == null)
            return;

        EditorGUI.BeginChangeCheck();

        selectedAttack.attackName =
            EditorGUILayout.TextField(
                "Name", selectedAttack.attackName);

        selectedAttack.startTime =
            EditorGUILayout.FloatField(
                "Spawn Time", selectedAttack.startTime);

        selectedAttack.duration =
            EditorGUILayout.FloatField(
                "Duration", selectedAttack.duration);

        // Show the actual world-space starting position.
        Vector2 displayedPosition =
            GetAttackPosition(selectedAttack);

        Vector2 editedPosition =
            EditorGUILayout.Vector2Field(
                "Start Position", displayedPosition);

        if (editedPosition != displayedPosition)
        {
            selectedAttack.position = editedPosition -
                OffbeatPathUtility.GetStartOffset(selectedAttack);
        }

        selectedAttack.size =
            EditorGUILayout.Vector2Field(
                "Size", selectedAttack.size);

        selectedAttack.visibleOutsideArena =
            EditorGUILayout.Toggle(
                "Visible Outside Arena",
                selectedAttack.visibleOutsideArena);

        selectedAttack.movementType =
            (OffbeatMovementType)EditorGUILayout.EnumPopup(
                "Movement", selectedAttack.movementType);

        selectedAttack.movementStartDelay =
            EditorGUILayout.FloatField(
                "Movement Start Delay",
                selectedAttack.movementStartDelay);

        selectedAttack.movementSpeed =
            EditorGUILayout.FloatField(
                "Movement Speed",
                selectedAttack.movementSpeed);

        if (selectedAttack.movementType ==
            OffbeatMovementType.BezierSpline)
        {
            EditorGUILayout.LabelField(
                "Trajectory Points", EditorStyles.boldLabel);

            if (GUILayout.Button("Add Point"))
            {
                if (selectedAttack.path == null)
                    selectedAttack.path = new List<BezierPoint>();

                Vector2 newPosition =
                    selectedAttack.path.Count == 0
                    ? Vector2.zero
                    : selectedAttack.path[
                        selectedAttack.path.Count - 1].position
                        + Vector2.right;

                BezierPoint point = new BezierPoint();
                point.position = newPosition;

                selectedAttack.path.Add(point);
                selectedPoint = selectedAttack.path.Count - 1;
            }

            EditorGUILayout.LabelField(
                "Drag green dots on the yellow path.");

            if (GUILayout.Button("Remove Selected Point") &&
                selectedAttack.path != null &&
                selectedPoint >= 0 &&
                selectedPoint < selectedAttack.path.Count)
            {
                selectedAttack.path.RemoveAt(selectedPoint);
                selectedPoint = -1;
            }

            EditorGUILayout.LabelField(
                "Points: " +
                (selectedAttack.path == null
                    ? 0 : selectedAttack.path.Count));
        }

        if (selectedAttack.movementType ==
            OffbeatMovementType.Straight)
        {
            EnsureStraightPath(selectedAttack);

            EditorGUILayout.LabelField(
                "Straight Path", EditorStyles.boldLabel);

            selectedAttack.bounceOffWalls =
                EditorGUILayout.Toggle(
                    "Bounce Off Walls",
                    selectedAttack.bounceOffWalls);

            if (selectedAttack.bounceOffWalls)
            {
                selectedAttack.maxBounces = Mathf.Max(
                    0,
                    EditorGUILayout.IntField(
                        "Max Bounces", selectedAttack.maxBounces));

                EditorGUILayout.HelpBox(
                    "Drag the first green dot to place the start, " +
                    "then drag the second to aim. The orange line " +
                    "previews the path and the cyan dots are bounces.",
                    MessageType.Info);
            }
            else
            {
                if (GUILayout.Button("Add Point"))
                {
                    Vector2 last = selectedAttack.straightPath[
                        selectedAttack.straightPath.Count - 1];

                    selectedAttack.straightPath.Add(
                        last + Vector2.right);

                    selectedPoint =
                        selectedAttack.straightPath.Count - 1;
                }

                if (GUILayout.Button("Remove Selected Point") &&
                    selectedAttack.straightPath.Count > 2 &&
                    selectedPoint >= 0 &&
                    selectedPoint < selectedAttack.straightPath.Count)
                {
                    selectedAttack.straightPath.RemoveAt(selectedPoint);
                    selectedPoint = -1;
                }

                EditorGUILayout.LabelField(
                    "Points: " + selectedAttack.straightPath.Count);
            }

            if (selectedPoint >= EditablePointCount(selectedAttack))
                selectedPoint = -1;
        }

        selectedAttack.rotationType =
            (OffbeatRotationType)EditorGUILayout.EnumPopup(
                "Rotation", selectedAttack.rotationType);

        selectedAttack.rotationSpeed =
            EditorGUILayout.FloatField(
                "Rotation Speed", selectedAttack.rotationSpeed);

        selectedAttack.rotateDuringDelay =
            EditorGUILayout.Toggle(
                "Rotate During Delay",
                selectedAttack.rotateDuringDelay);

        selectedAttack.rotateDuringMovement =
            EditorGUILayout.Toggle(
                "Rotate During Movement",
                selectedAttack.rotateDuringMovement);

        if (selectedAttack.attackType ==
            OffbeatAttackType.DirectionalBlock)
        {
            selectedAttack.safeSide =
                (OffbeatBlockSide)EditorGUILayout.EnumPopup(
                    "Safe Side", selectedAttack.safeSide);

            selectedAttack.anyDirection =
                EditorGUILayout.Toggle(
                    "Any Direction", selectedAttack.anyDirection);

            selectedAttack.blockAngle =
                EditorGUILayout.FloatField(
                    "Tilt (degrees, anticlockwise)",
                    selectedAttack.blockAngle);
        }

        if (selectedAttack.attackType ==
            OffbeatAttackType.Circle)
        {
            selectedAttack.circleRadius =
                EditorGUILayout.FloatField(
                    "Circle Radius", selectedAttack.circleRadius);

            selectedAttack.colourSeconds =
                EditorGUILayout.FloatField(
                    "Colour Seconds (red/blue, 0 = 6)",
                    selectedAttack.colourSeconds);
        }

        if (selectedAttack.attackType ==
            OffbeatAttackType.Slider)
        {
            selectedAttack.sliderShape =
                (OffbeatSliderShape)EditorGUILayout.EnumPopup(
                    "Slider Shape", selectedAttack.sliderShape);

            selectedAttack.sliderRepeats =
                EditorGUILayout.IntSlider(
                    "Repeats (back and forth)",
                    selectedAttack.sliderRepeats, 0, 6);

            selectedAttack.circleRadius =
                EditorGUILayout.FloatField(
                    "First Circle Hit Radius", selectedAttack.circleRadius);

            selectedAttack.colourSeconds =
                EditorGUILayout.FloatField(
                    "Colour Seconds (red/blue, 0 = 6)",
                    selectedAttack.colourSeconds);

            EditorGUILayout.HelpBox(
                "Keep Movement on Straight: its points are the slider's " +
                "track. Arc needs exactly 3 points. Bezier: repeat a point " +
                "to make a sharp corner. Movement Start Delay = how long the " +
                "ring takes to close on the first circle. Movement Speed = " +
                "how fast the ball slides.",
                MessageType.Info);
        }

        if (selectedAttack.attackType ==
            OffbeatAttackType.GdObstacle)
        {
            selectedAttack.gdKind =
                (OffbeatGdKind)EditorGUILayout.EnumPopup(
                    "GD Obstacle", selectedAttack.gdKind);

            selectedAttack.gdVariant =
                EditorGUILayout.IntSlider(
                    "Variant (spike clusters)",
                    selectedAttack.gdVariant, 0, 2);

            selectedAttack.gdCeiling =
                EditorGUILayout.Toggle(
                    "Hangs From Ceiling", selectedAttack.gdCeiling);
        }
        else if (selectedAttack.attackType ==
            OffbeatAttackType.PianoTile)
        {
            selectedAttack.pianoColumn =
                EditorGUILayout.IntSlider(
                    "Piano Column (1 = left)",
                    selectedAttack.pianoColumn, 1, 8);
        }
        else if (selectedAttack.attackType ==
            OffbeatAttackType.Arrow)
        {
            selectedAttack.arrowFacing =
                (OffbeatArrowFacing)EditorGUILayout.EnumPopup(
                    "Arrow Facing", selectedAttack.arrowFacing);
        }
        else
        {
            selectedAttack.color =
                (OffbeatAttackColor)EditorGUILayout.EnumPopup(
                    "Colour", selectedAttack.color);
        }

        if (GUILayout.Button("Delete Attack"))
        {
            stage.attacks.Remove(selectedAttack);
            selectedAttack = null;
            selectedPoint = -1;
        }

        if (EditorGUI.EndChangeCheck())
        {
            SaveStage();
            Repaint();
        }
    }
}