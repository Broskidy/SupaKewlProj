using UnityEngine;

public class TimedCircleTarget : MonoBehaviour
{
    public float timeToReach = 2.5f;
    public int damage = 1;

    private float timer;

    public PlayerHealth playerHealth;

    void Start()
    {
        timer = timeToReach;
    }

    void Update()
    {
        timer -= Time.deltaTime;

        if (timer > 0)
            return;

        // The player must still be inside when the timer ends.
        if (!PlayerInside())
        {
            Debug.Log("TARGET MISSED!");

            if (playerHealth != null)
                playerHealth.TakeDamage(damage);
        }
        else
        {
            Debug.Log("TARGET REACHED!");
        }

        Destroy(gameObject);
    }

    private bool PlayerInside()
    {
        Collider2D self = GetComponent<Collider2D>();
        if (self == null)
            return false;

        // Player counts as inside if their centre is in the circle.
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject == null)
            return false;

        return self.OverlapPoint(playerObject.transform.position);
    }
}
