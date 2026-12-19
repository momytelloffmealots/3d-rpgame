using UnityEngine;

public sealed class TVPuzzleGround : MonoBehaviour
{
    public System.Action<Rigidbody> OnBodyLanded { private get; set; }

    private void OnCollisionEnter(Collision collision)
    {
        // Báo Rigidbody vừa chạm sàn cho LandBlock để lọc đúng khối và kích hoạt tiếng BlockLand.
        if (collision.rigidbody != null)
            OnBodyLanded?.Invoke(collision.rigidbody);
    }
}
