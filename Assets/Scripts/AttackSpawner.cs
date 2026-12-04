
using UnityEngine;
using System.Collections;

public class AttackSpawner : MonoBehaviour
{
    [Header("Prefabs")]
    public DirectionalBlock blockPrefab;
    public TimedCircleTarget circlePrefab;
    public ArrowHazard arrowPrefab;
    public PlayerHealth playerHealth;

    void Start()
    {
        StartCoroutine(AttackPattern());
    }

    IEnumerator AttackPattern()
    {
        // Starting pause
        yield return new WaitForSeconds(1f);

        while (true)
        {
            // ATTACK 1: Block on the left
            SpawnStationaryBlock(
                new Vector2(-3f, 0f),
                BlockSide.Right
            );

            yield return new WaitForSeconds(1.5f);

            // ATTACK 2: Block on the right
            SpawnStationaryBlock(
                new Vector2(3f, 0f),
                BlockSide.Left
            );

            yield return new WaitForSeconds(1.5f);

            // ATTACK 3: Circle above the player
            SpawnCircleTarget(
                new Vector2(0f, 2f)
            );

            yield return new WaitForSeconds(2f);

            // ATTACK 4: Moving block from the right
            SpawnMovingBlock(
                new Vector2(6.7f, -1f),
                Vector2.left,
                BlockSide.Top
            );

            yield return new WaitForSeconds(2f);

            // ATTACK 5: Arrow from the left
            SpawnArrow(
                new Vector2(-6.7f, 1f),
                Vector2.right
            );

            yield return new WaitForSeconds(1f);

            // ATTACK 6: Arrow from the right
            SpawnArrow(
                new Vector2(6.7f, -1f),
                Vector2.left
            );

            // Pause before repeating
            yield return new WaitForSeconds(3f);
        }
    }

    void SpawnStationaryBlock(Vector2 position, BlockSide safeSide)
    {
        if (blockPrefab == null) return;

        DirectionalBlock block = Instantiate(
            blockPrefab,
            position,
            Quaternion.identity
        );

        block.playerHealth = playerHealth;
        block.moves = false;
        block.interactionDuration = 2.5f;
        block.safeSide = safeSide;
    }

    void SpawnMovingBlock(
        Vector2 position,
        Vector2 direction,
        BlockSide safeSide
    )
    {
        if (blockPrefab == null) return;

        DirectionalBlock block = Instantiate(
            blockPrefab,
            position,
            Quaternion.identity
        );

        block.playerHealth = playerHealth;
        block.moves = true;
        block.moveDirection = direction;
        block.moveSpeed = 3f;
        block.interactionDuration = 5f;
        block.safeSide = safeSide;
    }

    void SpawnCircleTarget(Vector2 position)
    {
        if (circlePrefab == null) return;

        TimedCircleTarget target = Instantiate(
            circlePrefab,
            position,
            Quaternion.identity
        );

        target.playerHealth = playerHealth;
    }

    void SpawnArrow(Vector2 position, Vector2 direction)
    {
        if (arrowPrefab == null) return;

        ArrowHazard arrow = Instantiate(
            arrowPrefab,
            position,
            Quaternion.identity
        );

        arrow.direction = direction;
        arrow.playerHealth = playerHealth;
    }
}
