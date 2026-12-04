
using UnityEditor;
using UnityEngine;

public class OffbeatChoreographyWindow : EditorWindow
{
    private OffbeatStage stage;
    private OffbeatAttack selectedAttack;
    private int selectedPoint = -1;
    private int selectedHandle = -1;

    private Rect arenaRect;
    private const float Scale = 50f;

    private bool draggingAttack;
    private bool resizingAttack;
    private bool draggingPoint;
    private bool draggingHandle;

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

        EditorGUILayout.EndHorizontal();

        DrawArena();
        DrawTimeline();
        DrawInspector();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        stage = (OffbeatStage)EditorGUILayout.ObjectField(
            stage, typeof(OffbeatStage), false, GUILayout.Width(230));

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

        if (string.IsNullOrEmpty(path)) return;

        stage = CreateInstance<OffbeatStage>();
        stage.stageName = "New Stage";

        AssetDatabase.CreateAsset(stage, path);
        SaveStage();
    }

    private void DuplicateStage()
    {
        if (stage == null) return;

        string path = EditorUtility.SaveFilePanelInProject(
            "Duplicate Stage", stage.stageName + " Copy", "asset", "");

        if (string.IsNullOrEmpty(path)) return;

        OffbeatStage copy = Instantiate(stage);
        copy.stageName += " Copy";

        AssetDatabase.CreateAsset(copy, path);
        stage = copy;
        selectedAttack = null;
        SaveStage();
    }

    private void SaveStage()
    {
        if (stage == null) return;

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
            attack.circleRadius = 1;

        if (type == OffbeatAttackType.DirectionalBlock)
            attack.safeSide = OffbeatBlockSide.Bottom;

        if (type == OffbeatAttackType.Arrow)
        {
            attack.path = new System.Collections.Generic.List<BezierPoint>
            {
                new BezierPoint(),
                new BezierPoint()
            };

            attack.path[0].position = Vector2.zero;
            attack.path[1].position = new Vector2(4, 0);
        }

        stage.attacks.Add(attack);
        selectedAttack = attack;
        SaveStage();
    }

    private Vector2 WorldToCanvas(Vector2 localPosition)
    {
        Vector2 worldPosition =
            selectedAttack.position + localPosition;

        return new Vector2(
            arenaRect.center.x + worldPosition.x * Scale,
            arenaRect.center.y - worldPosition.y * Scale);
    }

    private Vector2 CanvasToWorld(Vector2 canvasPosition)
    {
        return new Vector2(
            (canvasPosition.x - arenaRect.center.x) / Scale,
            (arenaRect.center.y - canvasPosition.y) / Scale);
    }

    private Vector2 AttackToLocal(Vector2 worldPosition)
    {
        return worldPosition - selectedAttack.position;
    }

    private void DrawArena()
    {
        EditorGUILayout.LabelField("Arena Editor", EditorStyles.boldLabel);

        arenaRect = GUILayoutUtility.GetRect(
            700, 420, GUILayout.ExpandWidth(true));

        EditorGUI.DrawRect(
            arenaRect, new Color(0.10f, 0.10f, 0.12f));

        Handles.BeginGUI();

        Handles.color = new Color(1, 1, 1, 0.08f);

        for (float x = arenaRect.x; x < arenaRect.xMax; x += 25)
            Handles.DrawLine(
                new Vector3(x, arenaRect.y),
                new Vector3(x, arenaRect.yMax));

        for (float y = arenaRect.y; y < arenaRect.yMax; y += 25)
            Handles.DrawLine(
                new Vector3(arenaRect.x, y),
                new Vector3(arenaRect.xMax, y));

        Rect arena = new Rect(
            arenaRect.center.x - 150,
            arenaRect.center.y - 150,
            300, 300);

        Handles.color = Color.white;
        Handles.DrawSolidRectangleWithOutline(
            arena, Color.clear, Color.white);

        foreach (OffbeatAttack attack in stage.attacks)
            DrawAttack(attack);

        if (selectedAttack != null)
            DrawBezierHandles();

        Handles.EndGUI();

        HandleArenaInput(arena);
    }

    private void DrawAttack(OffbeatAttack attack)
    {
        Vector2 center = new Vector2(
            arenaRect.center.x + attack.position.x * Scale,
            arenaRect.center.y - attack.position.y * Scale);

        Vector2 size = attack.size * Scale;

        Rect rect = new Rect(
            center.x - size.x / 2,
            center.y - size.y / 2,
            size.x, size.y);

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

        if (attack == selectedAttack &&
            attack.movementType == OffbeatMovementType.BezierSpline)
            DrawSpline(attack);
    }

    private void DrawSpline(OffbeatAttack attack)
    {
        if (attack.path == null || attack.path.Count < 2)
            return;

        for (int i = 0; i < attack.path.Count - 1; i++)
        {
            BezierPoint a = attack.path[i];
            BezierPoint b = attack.path[i + 1];

            Vector2 p0 = WorldToCanvas(a.position);
            Vector2 p1 = WorldToCanvas(a.position + a.handleOut);
            Vector2 p2 = WorldToCanvas(b.position + b.handleIn);
            Vector2 p3 = WorldToCanvas(b.position);

            Handles.DrawBezier(
                p0, p3, p1, p2, Color.yellow, null, 3);
        }
    }

    private void DrawBezierHandles()
    {
        if (selectedAttack.movementType !=
            OffbeatMovementType.BezierSpline ||
            selectedAttack.path == null)
            return;

        foreach (BezierPoint point in selectedAttack.path)
        {
            Vector2 anchor = WorldToCanvas(point.position);
            Vector2 incoming = WorldToCanvas(
                point.position + point.handleIn);
            Vector2 outgoing = WorldToCanvas(
                point.position + point.handleOut);

            Handles.color = Color.green;
            Handles.DrawLine(anchor, incoming);
            Handles.DrawLine(anchor, outgoing);
            Handles.DrawSolidDisc(anchor, Vector3.forward, 6);
            Handles.DrawSolidDisc(incoming, Vector3.forward, 5);
            Handles.DrawSolidDisc(outgoing, Vector3.forward, 5);
        }
    }

    private void HandleArenaInput(Rect arena)
    {
        Event e = Event.current;

        if (e.type == EventType.MouseDown && e.button == 0)
        {
            if (!arenaRect.Contains(e.mousePosition))
                return;

            if (selectedAttack != null &&
                selectedAttack.movementType ==
                OffbeatMovementType.BezierSpline)
            {
                if (TrySelectSplineHandle(e.mousePosition))
                {
                    draggingHandle = true;
                    e.Use();
                    return;
                }

                if (TrySelectSplineAnchor(e.mousePosition))
                {
                    draggingPoint = true;
                    e.Use();
                    return;
                }
            }

            foreach (OffbeatAttack attack in stage.attacks)
            {
                Vector2 center = new Vector2(
                    arenaRect.center.x + attack.position.x * Scale,
                    arenaRect.center.y - attack.position.y * Scale);

                Vector2 size = attack.size * Scale;

                Rect rect = new Rect(
                    center.x - size.x / 2,
                    center.y - size.y / 2,
                    size.x, size.y);

                Rect resize = new Rect(
                    rect.xMax - 10, rect.yMax - 10, 20, 20);

                if (resize.Contains(e.mousePosition))
                {
                    selectedAttack = attack;
                    resizingAttack = true;
                    resizeStart = e.mousePosition;
                    originalSize = attack.size;
                    e.Use();
                    return;
                }

                if (rect.Contains(e.mousePosition))
                {
                    selectedAttack = attack;
                    draggingAttack = true;
                    dragOffset = attack.position -
                        CanvasToWorld(e.mousePosition);
                    e.Use();
                    return;
                }
            }

            selectedAttack = null;
            e.Use();
        }

        if (e.type == EventType.MouseDrag)
        {
            if (draggingAttack && selectedAttack != null)
            {
                selectedAttack.position =
                    CanvasToWorld(e.mousePosition) + dragOffset;
                SaveStage();
                Repaint();
                e.Use();
            }

            if (resizingAttack && selectedAttack != null)
            {
                Vector2 delta = (e.mousePosition - resizeStart) / Scale;

                selectedAttack.size = new Vector2(
                    Mathf.Max(0.1f, originalSize.x + delta.x),
                    Mathf.Max(0.1f, originalSize.y - delta.y));

                SaveStage();
                Repaint();
                e.Use();
            }

            if (draggingPoint && selectedPoint >= 0)
            {
                selectedAttack.path[selectedPoint].position =
                    AttackToLocal(CanvasToWorld(e.mousePosition));

                SaveStage();
                Repaint();
                e.Use();
            }

            if (draggingHandle && selectedPoint >= 0)
            {
                Vector2 local = AttackToLocal(
                    CanvasToWorld(e.mousePosition));

                BezierPoint point = selectedAttack.path[selectedPoint];

                if (selectedHandle == 0)
                    point.handleIn = local - point.position;
                else
                    point.handleOut = local - point.position;

                SaveStage();
                Repaint();
                e.Use();
            }
        }

        if (e.type == EventType.MouseUp)
        {
            draggingAttack = false;
            resizingAttack = false;
            draggingPoint = false;
            draggingHandle = false;
            selectedPoint = -1;
            selectedHandle = -1;
        }
    }

    private bool TrySelectSplineAnchor(Vector2 mouse)
    {
        for (int i = 0; i < selectedAttack.path.Count; i++)
        {
            if (Vector2.Distance(
                mouse, WorldToCanvas(selectedAttack.path[i].position)) < 10)
            {
                selectedPoint = i;
                return true;
            }
        }

        return false;
    }

    private bool TrySelectSplineHandle(Vector2 mouse)
    {
        for (int i = 0; i < selectedAttack.path.Count; i++)
        {
            BezierPoint p = selectedAttack.path[i];

            if (Vector2.Distance(
                mouse, WorldToCanvas(p.position + p.handleIn)) < 10)
            {
                selectedPoint = i;
                selectedHandle = 0;
                return true;
            }

            if (Vector2.Distance(
                mouse, WorldToCanvas(p.position + p.handleOut)) < 10)
            {
                selectedPoint = i;
                selectedHandle = 1;
                return true;
            }
        }

        return false;
    }

    private void DrawTimeline()
    {
        EditorGUILayout.LabelField("Timeline", EditorStyles.boldLabel);

        Rect rect = GUILayoutUtility.GetRect(
            100, 100, GUILayout.ExpandWidth(true));

        EditorGUI.DrawRect(rect, new Color(0.12f, 0.12f, 0.14f));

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
            EditorGUILayout.TextField("Name", selectedAttack.attackName);

        selectedAttack.startTime =
            EditorGUILayout.FloatField("Spawn Time", selectedAttack.startTime);

        selectedAttack.duration =
            EditorGUILayout.FloatField("Duration", selectedAttack.duration);

        selectedAttack.position =
            EditorGUILayout.Vector2Field("Position", selectedAttack.position);

        selectedAttack.size =
            EditorGUILayout.Vector2Field("Size", selectedAttack.size);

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
                "Movement Speed", selectedAttack.movementSpeed);

        if (selectedAttack.movementType ==
            OffbeatMovementType.BezierSpline)
        {
            EditorGUILayout.LabelField(
                "Bezier Spline", EditorStyles.boldLabel);

            if (GUILayout.Button("Add Anchor Point"))
            {
                if (selectedAttack.path == null)
                    selectedAttack.path =
                        new System.Collections.Generic.List<BezierPoint>();

                selectedAttack.path.Add(new BezierPoint());
            }

            if (selectedAttack.path != null)
            {
                for (int i = 0; i < selectedAttack.path.Count; i++)
                {
                    BezierPoint p = selectedAttack.path[i];

                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                    EditorGUILayout.LabelField("Point " + (i + 1));

                    p.position = EditorGUILayout.Vector2Field(
                        "Position (relative)", p.position);

                    p.handleIn = EditorGUILayout.Vector2Field(
                        "Incoming Handle", p.handleIn);

                    p.handleOut = EditorGUILayout.Vector2Field(
                        "Outgoing Handle", p.handleOut);

                    if (GUILayout.Button("Remove Point"))
                    {
                        selectedAttack.path.RemoveAt(i);
                        break;
                    }

                    EditorGUILayout.EndVertical();
                }
            }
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
        }

        if (selectedAttack.attackType == OffbeatAttackType.Circle)
        {
            selectedAttack.circleRadius =
                EditorGUILayout.FloatField(
                    "Circle Radius", selectedAttack.circleRadius);
        }

        if (GUILayout.Button("Delete Attack"))
        {
            stage.attacks.Remove(selectedAttack);
            selectedAttack = null;
        }

        if (EditorGUI.EndChangeCheck())
        {
            SaveStage();
            Repaint();
        }
    }
}
