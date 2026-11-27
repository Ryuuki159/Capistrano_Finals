using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// §6 visual rule: items spawned by Weapon_Tile, De_Buff_Tile and Coin_Tile float
    /// and rotate in place. (Enemy_Tile spawns enemies, which do not float.)
    /// </summary>
    public class PickupFloatSpin : MonoBehaviour
    {
        [SerializeField] private float bobAmplitude = 0.15f;
        [SerializeField] private float bobSpeed = 2f;
        [SerializeField] private float rotationSpeed = 90f;

        private float baseY;
        private float timeOffset;

        private void Start()
        {
            baseY = transform.localPosition.y;
            timeOffset = Random.value * Mathf.PI * 2f;
        }

        private void Update()
        {
            Vector3 pos = transform.localPosition;
            pos.y = baseY + Mathf.Sin(Time.time * bobSpeed + timeOffset) * bobAmplitude;
            transform.localPosition = pos;

            transform.Rotate(0f, rotationSpeed * Time.deltaTime, 0f, Space.Self);
        }
    }
}
