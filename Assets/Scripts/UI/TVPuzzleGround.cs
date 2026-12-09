using UnityEngine;

public sealed class TVPuzzleGround : MonoBehaviour
{
    public System.Action<Rigidbody> OnBodyLanded { private get; set; }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.rigidbody != null)
            OnBodyLanded?.Invoke(collision.rigidbody);
    }
}
