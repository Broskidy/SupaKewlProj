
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
    public Vector2 arenaMin = new Vector2(-6f, -3.5f);
    public Vector2 arenaMax = new Vector2(6f, 3.5f);

    [Header("Circle Result")]
    public UnityEvent onCircleFailure;

    private Coroutine stageRoutine;

    private readonly List<GameObject> activeAttacks =
        new List<GameObject>();

    private SpriteMask arenaMask;
    private Sprite arenaMaskSprite;
    private Texture2D arenaMaskTexture;

    private void Awake()
    {
        CreateArenaMask();
    }

    private void Start()
    {
        if (playOnStart && stage != null)
            PlayStage();
    }

    private void OnDestroy()
    {
        if (arenaMask != null)
            Destroy(arenaMask.gameObject);

        if (arenaMaskSprite != null)
            Destroy(arenaMaskSprite);

        if (arenaMaskTexture != null)
            Destroy(arenaMaskTexture);
    }

    private void CreateArenaMask()
    {
        GameObject maskObject =
            new GameObject("Offbeat Arena Sprite Mask");

        arenaMask = maskObject.AddComponent<SpriteMask>();

        // Create a solid white square sprite for the mask.
        arenaMaskTexture = new Texture2D(1, 1);
        arenaMaskTexture.SetPixel(0, 0, Color.white);
        arenaMaskTexture.Apply();

        arenaMaskSprite = Sprite.Create(
            arenaMaskTexture,
            new Rect(0, 0, 1, 1),
            new Vector2(0.5f, 0.5f),
            1f);

        arenaMask.sprite = arenaMaskSprite;

        Vector2 arenaSize = arenaMax - arenaMin;
        Vector2 arenaCenter = (arenaMin + arenaMax) * 0.5f;

        maskObject.transform.position =
            new Vector3(arenaCenter.x, arenaCenter.y, 0);

        maskObject.transform.localScale =
            new Vector3(arenaSize.x, arenaSize.y, 1);

        // Allow the mask to affect sprites across the Default layer.
        int defaultLayer = SortingLayer.NameToID("Default");

        arenaMask.isCustomRangeActive = true;
        arenaMask.backSortingLayerID = defaultLayer;
        arenaMask.frontSortingLayerID = defaultLayer;
        arenaMask.backSortingOrder = -32768;
        arenaMask.frontSortingOrder = 32767;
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

        Vector2 startOffset = Vector2.zero;

        if (settings.movementType ==
            OffbeatMovementType.BezierSpline &&
            settings.path != null &&
            settings.path.Count > 0)
        {
            startOffset = settings.path[0].position;
        }

        Vector3 spawnPosition = new Vector3(
            settings.position.x + startOffset.x,
            settings.position.y + startOffset.y,
            0);

        GameObject instance = Instantiate(
            prefab, spawnPosition, Quaternion.identity);

        instance.transform.localScale = Vector3.Scale(
            instance.transform.localScale,
            new Vector3(settings.size.x, settings.size.y, 1));

        SetAttackMask(instance, settings.visibleOutsideArena);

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

    private void SetAttackMask(
        GameObject attack, bool visibleOutsideArena)
    {
        SpriteRenderer[] renderers =
            attack.GetComponentsInChildren<SpriteRenderer>(true);

        foreach (SpriteRenderer renderer in renderers)
        {
            if (visibleOutsideArena)
            {
                renderer.maskInteraction =
                    SpriteMaskInteraction.None;
            }
            else
            {
                renderer.maskInteraction =
                    SpriteMaskInteraction.VisibleInsideMask;

                // Keep the arena border above the attack.
                renderer.sortingLayerID =
                    SortingLayer.NameToID("Default");

                renderer.sortingOrder = -1;
            }
        }
    }

    private IEnumerator RunAttack(
        GameObject instance, OffbeatAttack settings)
    {
        float elapsed = 0f;
        float movementElapsed = 0f;

        float delay = Mathf.Max(
            0, settings.movementStartDelay);

        Vector3 origin = new Vector3(
            settings.position.x,
            settings.position.y,
            0);

        List<Vector2> sampledPath = null;
        float pathLength = 0f;

        bool isArrow =
            settings.attackType == OffbeatAttackType.Arrow;

        if (settings.movementType ==
            OffbeatMovementType.BezierSpline)
        {
            sampledPath = BuildSampledPath(settings.path);
            pathLength = GetPathLength(sampledPath);
        }

        // Arrows finish at the end of their path.
        // Other attacks finish when their duration expires.
        while (instance != null &&
               (isArrow
                   ? movementElapsed < GetTravelTime(pathLength, settings.movementSpeed)
                   : elapsed < settings.duration))
        {
            float delta = Time.deltaTime;
            elapsed += delta;

            bool inDelay = elapsed < delay;

            bool shouldRotate =
                (inDelay && settings.rotateDuringDelay) ||
                (!inDelay && settings.rotateDuringMovement);

            if (shouldRotate &&
                settings.rotationType ==
                OffbeatRotationType.ConstantSpin)
            {
                instance.transform.Rotate(
                    0, 0,
                    settings.rotationSpeed * delta);
            }

            if (!inDelay)
            {
                movementElapsed += delta;

                if (settings.movementType ==
                    OffbeatMovementType.Straight)
                {
                    instance.transform.position +=
                        Vector3.right *
                        settings.movementSpeed * delta;
                }
                else if (settings.movementType ==
                         OffbeatMovementType.BezierSpline &&
                         sampledPath != null &&
                         sampledPath.Count > 0)
                {
                    float distance = Mathf.Min(
                        settings.movementSpeed * movementElapsed,
                        pathLength);

                    Vector2 offset = GetPointAtDistance(
                        sampledPath, distance);

                    instance.transform.position = origin +
                        new Vector3(offset.x, offset.y, 0);

                    if (settings.rotationType ==
                        OffbeatRotationType.FollowMovement)
                    {
                        Vector2 direction = GetDirectionAtDistance(
                            sampledPath, distance);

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
            }

            yield return null;
        }

        if (instance != null &&
            settings.attackType == OffbeatAttackType.Circle &&
            player != null)
        {
            bool playerInside = Vector2.Distance(
                player.position,
                instance.transform.position) <=
                settings.circleRadius;

            if (!playerInside)
                onCircleFailure.Invoke();
        }

        if (instance != null)
            Destroy(instance);

        activeAttacks.Remove(instance);
    }

    private float GetTravelTime(float length, float speed)
    {
        if (speed <= 0)
            return float.MaxValue;

        return length / speed;
    }

    private List<Vector2> BuildSampledPath(
        List<BezierPoint> points)
    {
        List<Vector2> samples = new List<Vector2>();

        if (points == null || points.Count == 0)
            return samples;

        if (points.Count == 1)
        {
            samples.Add(points[0].position);
            return samples;
        }

        const int samplesPerSegment = 40;

        for (int segment = 0;
             segment < points.Count - 1;
             segment++)
        {
            for (int i = 0; i < samplesPerSegment; i++)
            {
                float t = i / (float)samplesPerSegment;

                samples.Add(
                    EvaluateSegment(points, segment, t));
            }
        }

        samples.Add(points[points.Count - 1].position);

        return samples;
    }

    private Vector2 EvaluateSegment(
        List<BezierPoint> points,
        int segment,
        float t)
    {
        Vector2 p0 =
            points[Mathf.Max(0, segment - 1)].position;

        Vector2 p1 = points[segment].position;
        Vector2 p2 = points[segment + 1].position;

        Vector2 p3 =
            points[Mathf.Min(
                points.Count - 1, segment + 2)].position;

        float t2 = t * t;
        float t3 = t2 * t;

        return 0.5f * (
            2f * p1 +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    private float GetPathLength(List<Vector2> path)
    {
        float length = 0f;

        for (int i = 1; i < path.Count; i++)
        {
            length += Vector2.Distance(
                path[i - 1], path[i]);
        }

        return length;
    }

    private Vector2 GetPointAtDistance(
        List<Vector2> path, float distance)
    {
        if (path == null || path.Count == 0)
            return Vector2.zero;

        float travelled = 0f;

        for (int i = 1; i < path.Count; i++)
        {
            float segmentLength = Vector2.Distance(
                path[i - 1], path[i]);

            if (travelled + segmentLength >= distance)
            {
                float t = segmentLength > 0
                    ? (distance - travelled) / segmentLength
                    : 0;

                return Vector2.Lerp(
                    path[i - 1], path[i], t);
            }

            travelled += segmentLength;
        }

        return path[path.Count - 1];
    }

    private Vector2 GetDirectionAtDistance(
        List<Vector2> path, float distance)
    {
        Vector2 a = GetPointAtDistance(path, distance);
        Vector2 b = GetPointAtDistance(
            path, distance + 0.05f);

        return (b - a).normalized;
    }
}
