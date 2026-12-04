
using UnityEngine;

public class TimedCircleTarget : MonoBehaviour
{
    public float timeToReach = 2.5f;
    public int damage = 1;

    private float timer;
    private bool completed = false;

    public PlayerHealth playerHealth;

    void Start()
    {
        timer = timeToReach;
    }

    void Update()
    {
        if (completed)
            return;

        timer -= Time.deltaTime;

        if (timer <= 0)
        {
            MissTarget();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (completed)
            return;

        if (other.CompareTag("Player"))
        {
            completed = true;

            Debug.Log("TARGET REACHED!");

            Destroy(gameObject);
        }
    }

    void MissTarget()
    {
        completed = true;

        Debug.Log("TARGET MISSED!");

        if (playerHealth != null)
        {
            playerHealth.TakeDamage(damage);
        }

        Destroy(gameObject);
    }
}
