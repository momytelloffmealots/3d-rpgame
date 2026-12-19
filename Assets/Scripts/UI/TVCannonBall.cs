using UnityEngine;

// Impulse on impact, with the same ground-clear objective as the reference demo.
public sealed class TVCannonBall : MonoBehaviour
{
    public System.Action<Rigidbody> OnHit { private get; set; }
    private bool resolved;
    private void OnCollisionEnter(Collision collision)
    {
        if (resolved) return;
        resolved = true;
        // TVBlockPuzzle gắn HitBlock vào callback này. HitBlock mới quyết định có phát tiếng trúng khối hay không.
        OnHit?.Invoke(collision.rigidbody);
        var bodies = transform.parent.GetComponentsInChildren<Rigidbody>();
        foreach (var body in bodies)
        {
            if (body.gameObject == gameObject) continue;
            body.AddExplosionForce(12f, transform.position, 2.8f, 0.4f, ForceMode.Impulse);
        }
        Destroy(gameObject);
    }
}
