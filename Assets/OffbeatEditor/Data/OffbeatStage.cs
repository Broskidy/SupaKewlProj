
using UnityEngine;
using System;
using System.Collections.Generic;

public enum OffbeatAttackType
{
    DirectionalBlock,
    Circle,
    Arrow
}

public enum OffbeatMovementType
{
    Stationary,
    Straight,
    BezierSpline
}

public enum OffbeatRotationType
{
    None,
    ConstantSpin,
    FollowMovement
}

public enum OffbeatBlockSide
{
    Top,
    Bottom,
    Left,
    Right
}

[Serializable]
public class BezierPoint
{
    // Position of the anchor, in arena coordinates.
    public Vector2 position;

    // Handle positions are offsets relative to the anchor.
    public Vector2 handleIn = new Vector2(-0.5f, 0f);
    public Vector2 handleOut = new Vector2(0.5f, 0f);
}

[Serializable]
public class OffbeatAttack
{
    [Header("Identity")]
    public string attackName = "New Attack";
    public OffbeatAttackType attackType;

    [Header("Timing")]
    [Min(0f)] public float startTime;
    [Min(0.01f)] public float duration = 2f;
    [Min(0f)] public float movementStartDelay;

    [Header("Position and Size")]
    public Vector2 position;
    public Vector2 size = Vector2.one;

    [Header("Visibility")]
    public bool visibleOutsideArena;

    [Header("Movement")]
    public OffbeatMovementType movementType;
    public float movementSpeed = 3f;
    public List<BezierPoint> path = new List<BezierPoint>();

    [Header("Rotation")]
    public OffbeatRotationType rotationType;
    public float rotationSpeed = 180f;
    public bool rotateDuringDelay = true;
    public bool rotateDuringMovement = true;

    [Header("Directional Block")]
    public OffbeatBlockSide safeSide;

    [Header("Circle")]
    public float circleRadius = 1f;
}

[CreateAssetMenu(
    fileName = "New Offbeat Stage",
    menuName = "Offbeat/Create Battle Stage"
)]
public class OffbeatStage : ScriptableObject
{
    [Header("Stage Information")]
    public string stageName = "New Stage";
    [Min(1f)] public float stageLength = 30f;

    [Header("Attacks")]
    public List<OffbeatAttack> attacks =
        new List<OffbeatAttack>();
}

[CreateAssetMenu(
    fileName = "New Offbeat Battle",
    menuName = "Offbeat/Create Battle"
)]
public class OffbeatBattle : ScriptableObject
{
    public string battleName = "New Battle";
    public List<OffbeatStage> stages =
        new List<OffbeatStage>();
}
