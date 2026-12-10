using UnityEngine;
using System.Collections.Generic;

// Shared path logic used by both the runtime stage player and the
// choreography editor, so the editor preview matches the game exactly.
public static class OffbeatPathUtility
{
    // How far a path with no end point travels (legacy "Straight" attacks).
    private const float OpenEndedLength = 100f;

    // Where the attack actually spawns, relative to attack.position.
    public static Vector2 GetStartOffset(OffbeatAttack attack)
    {
        if (attack.movementType == OffbeatMovementType.BezierSpline &&
            attack.path != null && attack.path.Count > 0)
            return attack.path[0].position;

        if (attack.movementType == OffbeatMovementType.Straight &&
            attack.straightPath != null && attack.straightPath.Count > 0)
            return attack.straightPath[0];

        return Vector2.zero;
    }

    // Builds the straight-line path for an attack as a list of points
    // relative to attack.position.
    //
    // Without bouncing, this is just the straight-line segments the
    // designer placed. With bouncing, the attack leaves the first point
    // heading towards the second, and reflects off the arena walls up to
    // maxBounces times. The centre of the attack turns around exactly on
    // the wall line. After the last bounce it carries on straight for
    // exitLength units so it can leave the arena.
    public static List<Vector2> BuildStraightPath(
        OffbeatAttack attack,
        Vector2 arenaMin,
        Vector2 arenaMax,
        float exitLength)
    {
        List<Vector2> result = new List<Vector2>();
        List<Vector2> points = attack.straightPath;

        Vector2 start = (points != null && points.Count > 0)
            ? points[0] : Vector2.zero;

        // No direction given: fly right, like the old behaviour.
        if (points == null || points.Count < 2)
        {
            result.Add(start);
            result.Add(start + Vector2.right * OpenEndedLength);
            return result;
        }

        if (!attack.bounceOffWalls)
        {
            result.AddRange(points);
            return result;
        }

        Vector2 direction = (points[1] - points[0]).normalized;

        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector2.right;

        // The attack bounces when its centre reaches the arena walls.
        Vector2 min = arenaMin;
        Vector2 max = arenaMax;

        // Work in world space so the walls line up, then convert back.
        Vector2 origin = attack.position;
        Vector2 position = origin + start;

        result.Add(start);

        int bounces = Mathf.Max(0, attack.maxBounces);

        for (int i = 0; i < bounces; i++)
        {
            float tx = DistanceToWall(
                position.x, direction.x, min.x, max.x);

            float ty = DistanceToWall(
                position.y, direction.y, min.y, max.y);

            float t = Mathf.Min(tx, ty);

            if (float.IsInfinity(t))
                break;

            position += direction * t;
            result.Add(position - origin);

            // Flip whichever axis hit a wall (both if it hit a corner).
            if (tx <= ty + 0.0001f)
                direction.x = -direction.x;

            if (ty <= tx + 0.0001f)
                direction.y = -direction.y;
        }

        result.Add(position - origin + direction * exitLength);

        return result;
    }

    // Distance along one axis until the attack hits a wall it is moving
    // towards. Infinity if it is not moving that way, or is already past
    // the wall (for example, flying in from outside the arena).
    private static float DistanceToWall(
        float position, float direction, float min, float max)
    {
        if (direction > 0.0001f)
        {
            float t = (max - position) / direction;
            return t >= 0f ? t : float.PositiveInfinity;
        }

        if (direction < -0.0001f)
        {
            float t = (min - position) / direction;
            return t >= 0f ? t : float.PositiveInfinity;
        }

        return float.PositiveInfinity;
    }
}