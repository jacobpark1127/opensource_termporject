using UnityEngine;

public sealed class MotorContact : MonoBehaviour
{
    public MotorStage Stage { get; set; }
    void OnCollisionEnter(Collision collision) => Stage?.NoteCollision(collision.collider);
    void OnCollisionStay(Collision collision) => Stage?.NoteCollision(collision.collider);
}

