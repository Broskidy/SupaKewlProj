
using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;

public class OffbeatRuntimeAttack : MonoBehaviour
{
    private OffbeatAttack settings;
    private Vector2 arenaMin;
    private Vector2 arenaMax;
    private Transform player;
    private UnityEvent circleFailure;

    private float elapsed;
    private float travelled;
    private float totalPathLength;

    private List<float> segmentLengths =
        new List<float>();

    private float spinAngle;

    public void Configure(
        OffbeatAttack attack,
        Vector2 min,
        Vector2 max,
        Transform playerTransform,
        UnityEvent failureEvent)
    {
        settings = attack;
        arenaMin = min;
        arenaMax = max;
        player = playerTransform;
        circleFailure = failureEvent;

        CalculatePathLength();
    }

    private void Update()
    {
        if (settings == null)
            return;

        elapsed += Time.deltaTime;

        bool moving =
            elapsed >= settings.movementStartDelay;

        bool rotating =
            moving
            ? settings.rotateDuringMovement
            : settings.rotateDuringDelay;

        if (rotating &&
            settings.rotationType ==
            OffbeatRotationType.ConstantSpin)
        {
            spinAngle += settings.rotationSpeed *
                         Time.deltaTime;
        }

        if (moving)
        {
            if (settings.movementType ==
                OffbeatMovementType.Straight)
            {
                transform.position +=
                    Vector3.right *
                    settings.movementSpeed *
                    Time.deltaTime;
            }

            if (settings.movementType ==
                OffbeatMovementType.BezierSpline)
            {
                travelled += settings.movementSpeed *
                             Time.deltaTime;

                float t = totalPathLength > 0f
                    ? Mathf.Clamp01(
                        travelled / totalPathLength)
                    : 1f;

                transform.position = EvaluatePath(t);
            }
        }

        if (settings.rotationType ==
            OffbeatRotationType.FollowMovement &&
            moving)
        {
            if (settings.movementType ==
                OffbeatMovementType.BezierSpline)
            {
                Vector3 direction =
                    EvaluatePath(0.99f) -
                    EvaluatePath(0.98f);

                if (direction.sqrMagnitude > 0.001f)
                {
                    spinAngle = Mathf.Atan2(
                        direction.y,
                        direction.x) * Mathf.Rad2Deg;
                }
            }
        }

        transform.rotation =
            Quaternion.Euler(0f, 0f, spinAngle);

        UpdateVisibility();
    }

    private void LateUpdate()
    {
        if (settings == null)
            return;

        if (settings.attackType ==
            OffbeatAttackType.Circle &&
            elapsed >= settings.duration)
        {
            CheckCircleSafety();
        }
    }

    private void CheckCircleSafety()
    {
        if (player == null)
        {
            Debug.LogWarning(
                "Offbeat: Circle has no player assigned.");

            enabled = false;
            return;
        }

        float radius = settings.circleRadius;

        bool inside = Vector2.Distance(
            player.position,
            transform.position) <= radius;

        if (!inside && circleFailure != null)
            circleFailure.Invoke();

        Destroy(gameObject);
    }

    private void UpdateVisibility()
    {
        bool inside =
            transform.position.x >= arenaMin.x &&
            transform.position.x <= arenaMax.x &&
            transform.position.y >= arenaMin.y &&
            transform.position.y <= arenaMax.y;

        bool visible =
            settings.visibleOutsideArena || inside;

        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            r.enabled = visible;
    }

    private void CalculatePathLength()
    {
        segmentLengths.Clear();
        totalPathLength = 0f;

        if (settings.path.Count < 2)
            return;

        for (int i = 0; i < settings.path.Count - 1; i++)
        {
            float length = 0f;
            Vector2 previous = EvaluateSegment(i, 0f);

            for (int j = 1; j <= 30; j++)
            {
                Vector2 current = EvaluateSegment(
                    i, j / 30f);

                length += Vector2.Distance(
                    previous, current);

                previous = current;
            }

            segmentLengths.Add(length);
            totalPathLength += length;
        }
    }

    private Vector2 EvaluatePath(float t)
    {
        if (settings.path.Count == 0)
            return settings.position;

        if (settings.path.Count == 1)
            return settings.path[0].position;

        float targetDistance = t * totalPathLength;
        float accumulated = 0f;

        for (int i = 0; i < segmentLengths.Count; i++)
        {
            float length = segmentLengths[i];

            if (targetDistance <= accumulated + length ||
                i == segmentLengths.Count - 1)
            {
                float local = length > 0f
                    ? (targetDistance - accumulated) / length
                    : 1f;

                return EvaluateSegment(i, local);
            }

            accumulated += length;
        }

        return settings.path[
            settings.path.Count - 1].position;
    }

    private Vector2 EvaluateSegment(int index, float t)
    {
        BezierPoint a = settings.path[index];
        BezierPoint b = settings.path[index + 1];

        Vector2 p0 = a.position;
        Vector2 p1 = a.position + a.handleOut;
        Vector2 p2 = b.position + b.handleIn;
        Vector2 p3 = b.position;

        float u = 1f - t;

        return u * u * u * p0 +
               3f * u * u * t * p1 +
               3f * u * t * t * p2 +
               t * t * t * p3;
    }
}
