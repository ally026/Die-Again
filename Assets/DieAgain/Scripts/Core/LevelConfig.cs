using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// One per chamber scene. Holds the rules the GameManager applies to that chamber:
    /// death budget, echo limit, echo mode and so on.
    /// </summary>
    public class LevelConfig : MonoBehaviour
    {
        [Header("Chamber")]
        public string chamberTitle = "Chamber";
        [Tooltip("Scene to load after this chamber. Leave empty to use the next scene in Build Settings.")]
        public string nextSceneName = "";
        public Transform playerSpawn;

        [Header("Death rules")]
        [Tooltip("Deaths allowed in this chamber. Dying with 0 remaining fails the chamber.")]
        [Min(1)] public int deathBudget = 8;
        [Tooltip("Below this Y the player dies from falling.")]
        public float killY = -15f;

        [Header("Echo rules")]
        [Tooltip("Maximum echoes at once. The oldest echo is removed when a new one is made.")]
        [Min(0)] public int echoLimit = 3;
        public EchoMode echoMode = EchoMode.Replay;
        [Tooltip("If true, a resting echo is solid and the player can stand on it.")]
        public bool echoesAreSolid = true;

        [Header("Optional systems")]
        public bool deathAbilitiesEnabled = true;
        public bool corruptionEnabled = true;

        [Header("Audio")]
        public AudioClip music;

        [Header("Camera bounds (world X)")]
        public float cameraMinX = -100f;
        public float cameraMaxX = 100f;

        public Vector2 SpawnPosition => playerSpawn ? (Vector2)playerSpawn.position : (Vector2)transform.position;

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawLine(new Vector3(cameraMinX, killY), new Vector3(cameraMaxX, killY));
        }
    }
}
