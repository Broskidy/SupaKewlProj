
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Events;

public class OffbeatStagePlayer : MonoBehaviour
{
    [Header("Stage")]
    public OffbeatStage stage;
    public bool playOnStart;

    [Header("Attack Prefabs")]
    public GameObject blockPrefab;
    public GameObject circlePrefab;
    public GameObject arrowPrefab;

    [Header("References")]
    public Transform player;

    [Header("Arena Bounds - World Coordinates")]
    public Vector2 arenaMin = new Vector2(-4, -3);
    public Vector2 arenaMax = new Vector2(4, 3);

    [Header("Circle Result")]
    public UnityEvent onCircleFailure;

    private Coroutine stageRoutine;
    private readonly List<GameObject> activeAttacks =
        new List<GameObject>();

    private void Start()
    {
        if (playOnStart && stage != null)
            PlayStage();
    }

    public void PlayStage()
    {
        StopStage();
        stageRoutine = StartCoroutine(PlayStageRoutine());
    }

    public void StopStage()
    {
        if (stageRoutine != null)
            StopCoroutine(stageRoutine);

        stageRoutine = null;

        foreach (GameObject attack in activeAttacks)
        {
            if (attack != null)
                Destroy(attack);
        }

        activeAttacks.Clear();
    }

    private IEnumerator PlayStageRoutine()
    {
        if (stage == null)
            yield break;

        List<OffbeatAttack> ordered =
            new List<OffbeatAttack>(stage.attacks);

        ordered.Sort((a, b) =>
            a.startTime.CompareTo(b.startTime));

        float elapsed = 0f;
        int nextAttack = 0;

        while (elapsed < stage.stageLength)
        {
            while (nextAttack < ordered.Count &&
                   ordered[nextAttack].startTime <= elapsed)
            {
                SpawnAttack(ordered[nextAttack]);
                nextAttack++;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        stageRoutine = null;
    }

    private void SpawnAttack(OffbeatAttack settings)
    {
        GameObject prefab = GetPrefab(settings.attackType);

        if (prefab == null)
        {
            Debug.LogWarning(
                "Missing prefab for " + settings.attackType);
            return;
        }

        Vector3 spawnPosition = new Vector3(
            settings.position.x,
            settings.position.y,
            0);

        GameObject instance = Instantiate(
            prefab, spawnPosition, Quaternion.identity);

        instance.transform.localScale = Vector3.Scale(
            instance.transform.localScale,
            new Vector3(settings.size.x, settings.size.y, 1));

        activeAttacks.Add(instance);

        StartCoroutine(RunAttack(instance, settings));
    }

    private GameObject GetPrefab(OffbeatAttackType type)
    {
        switch (type)
        {
            case OffbeatAttackType.DirectionalBlock:
                return blockPrefab;

            case OffbeatAttackType.Circle:
                return circlePrefab;

            case OffbeatAttackType.Arrow:
                return arrowPrefab;

            default:
                return null;
        }
    }

    private IEnumerator RunAttack(
        GameObject instance, OffbeatAttack settings)
    {
        float elapsed = 0f;
        float delay = Mathf.Max(0, settings.movementStartDelay);

        while (instance != null && elapsed < settings.duration)
        {
            float delta = Time.deltaTime;
            elapsed += delta;

            bool inDelay = elapsed < delay;

            bool shouldRotate =
                (!inDelay && settings.rotateDuringMovement) ||
                (inDelay && settings.rotateDuringDelay);

            if (shouldRotate &&
                settings.rotationType == OffbeatRotationType.ConstantSpin)
            {
                instance.transform.Rotate(
                    0, 0,
                    settings.rotationSpeed * delta);
            }

            if (!inDelay)
            {
                float movementTime = elapsed - delay;

                if (settings.movementType ==
                    OffbeatMovementType.Straight)
                {
                    instance.transform.position +=
                        Vector3.right *
                        settings.movementSpeed * delta;
                }

                if (settings.movementType ==
                    OffbeatMovementType.BezierSpline)
                {
                    Vector2 offset = EvaluateBezierDistance(
                        settings.path,
                        settings.movementSpeed * movementTime);

                    instance.transform.position = new Vector3(
                        settings.position.x + offset.x,
                        settings.position.y + offset.y,
                        instance.transform.position.z);
                }

                if (settings.rotationType ==
                    OffbeatRotationType.FollowMovement)
                {
                    Vector2 direction = GetMovementDirection(
                        settings.path,
                        settings.movementType,
                        settings.movementSpeed * movementTime);

                    if (direction.sqrMagnitude > 0.001f)
                    {
                        float angle = Mathf.Atan2(
                            direction.y, direction.x) *
                            Mathf.Rad2Deg;

                        instance.transform.rotation =
                            Quaternion.Euler(0, 0, angle);
                    }
                }
            }

            if (!settings.visibleOutsideArena)
                SetVisible(instance, IsInsideArena(
                    instance.transform.position));

            yield return null;
        }

        if (instance != null &&
            settings.attackType == OffbeatAttackType.Circle &&
            player != null)
        {
            float radius = settings.circleRadius;

            bool playerInside =
                Vector2.Distance(
                    player.position,
                    instance.transform.position) <= radius;

            if (!playerInside)
                onCircleFailure.Invoke();
        }

        if (instance != null)
            Destroy(instance);

        activeAttacks.Remove(instance);
    }

    private bool IsInsideArena(Vector3 position)
    {
        return position.x >= arenaMin.x &&
               position.x <= arenaMax.x &&
               position.y >= arenaMin.y &&
               position.y <= arenaMax.y;
    }

    private void SetVisible(GameObject target, bool visible)
    {
        Renderer[] renderers =
            target.GetComponentsInChildren<Renderer>();

        foreach (Renderer renderer in renderers)
            renderer.enabled = visible;
    }

    private Vector2 EvaluateBezierDistance(
        List<BezierPoint> points, float distance)
    {
        if (points == null || points.Count < 2)
            return Vector2.zero;

        float remaining = Mathf.Max(0, distance);

        for (int segment = 0;
             segment < points.Count - 1;
             segment++)
        {
            float length = EstimateSegmentLength(
                points[segment], points[segment + 1]);

            if (remaining <= length || segment == points.Count - 2)
            {
                float t = length > 0
                    ? Mathf.Clamp01(remaining / length)
                    : 1;

                return EvaluateSegment(
                    points[segment], points[segment + 1], t);
            }

            remaining -= length;
        }

        return points[points.Count - 1].position;
    }

    private float EstimateSegmentLength(
        BezierPoint a, BezierPoint b)
    {
        float length = 0;
        Vector2 previous = a.position;

        for (int i = 1; i <= 20; i++)
        {
            Vector2 current = EvaluateSegment(a, b, i / 20f);
            length += Vector2.Distance(previous, current);
            previous = current;
        }

        return length;
    }

    private Vector2 EvaluateSegment(
        BezierPoint a, BezierPoint b, float t)
    {
        Vector2 p0 = a.position;
        Vector2 p1 = a.position + a.handleOut;
        Vector2 p2 = b.position + b.handleIn;
        Vector2 p3 = b.position;

        float u = 1 - t;

        return
            u * u * u * p0 +
            3 * u * u * t * p1 +
            3 * u * t * t * p2 +
            t * t * t * p3;
    }

    private Vector2 GetMovementDirection(
        List<BezierPoint> points,
        OffbeatMovementType movementType,
        float distance)
    {
        if (movementType != OffbeatMovementType.BezierSpline ||
            points == null || points.Count < 2)
            return Vector2.right;

        Vector2 a = EvaluateBezierDistance(points, distance);
        Vector2 b = EvaluateBezierDistance(points, distance + 0.05f);

        return (b - a).normalized;
    }
}
