using UnityEngine;

public class SideHitbox : MonoBehaviour
{
    public BlockSide side;

    private DirectionalBlock parentBlock;

    void Awake()
    {
        parentBlock = GetComponentInParent<DirectionalBlock>();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        PlayerHealth health =
            other.GetComponent<PlayerHealth>();

        if (health == null)
            health = other.GetComponentInParent<PlayerHealth>();

        if (health != null && parentBlock != null)
        {
            parentBlock.HandleSideContact(side, health);
        }
    }

    public void SetAppearance(bool isSafe)
    {
        SpriteRenderer sprite =
            GetComponent<SpriteRenderer>();

        if (sprite != null)
        {
            sprite.color = isSafe
                ? Color.green
                : Color.red;
        }
    }
}