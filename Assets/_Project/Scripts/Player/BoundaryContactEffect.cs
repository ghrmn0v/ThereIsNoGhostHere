using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Player
{
    public sealed class BoundaryContactEffect : NetworkBehaviour
    {
        [SerializeField] private Material effectMaterial;
        [SerializeField] private Color color = new(.15f,.68f,1f,.85f);
        [SerializeField, Min(.05f)] private float duration = .45f;
        [SerializeField, Min(.1f)] private float size = .85f;
        [SerializeField, Min(.01f)] private float intensity = 1f;
        [SerializeField, Min(.05f)] private float cooldown = .42f;
        [SerializeField, Min(1f)] private float visibilityDistance = 22f;

        private float nextEffect;

        public void Report(Vector3 point, Vector3 normal)
        {
            if (!IsSpawned || !IsServer || NetworkManager.ShutdownInProgress ||
                Time.unscaledTime < nextEffect)
                return;

            nextEffect = Time.unscaledTime + cooldown;
            ContactRpc(point, normal);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void ContactRpc(Vector3 point, Vector3 normal)
        {
            var player = NetworkManager.LocalClient?.PlayerObject;
            if (player == null || effectMaterial == null ||
                (player.transform.position-point).sqrMagnitude > visibilityDistance*visibilityDistance)
                return;

            StartCoroutine(Fade(point, normal));
        }

        private IEnumerator Fade(Vector3 point, Vector3 normal)
        {
            var effect = new GameObject("BoundaryContact").AddComponent<LineRenderer>();
            effect.transform.SetParent(transform,false);
            effect.transform.SetPositionAndRotation(point + normal * .025f, Quaternion.LookRotation(normal));
            effect.useWorldSpace = false;
            effect.loop = true;
            effect.positionCount = 32;
            effect.widthMultiplier = .045f;
            effect.sharedMaterial = effectMaterial;
            for (int i = 0; i < effect.positionCount; i++)
            {
                float a = i * Mathf.PI * 2f / effect.positionCount;
                effect.SetPosition(i,new Vector3(Mathf.Cos(a),Mathf.Sin(a),0) * (size*.5f));
            }

            var block = new MaterialPropertyBlock();
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed/duration;
                Color tint = color * intensity;
                tint.a = color.a*(1-t);
                block.SetColor("_BaseColor", tint);
                effect.SetPropertyBlock(block);
                effect.transform.localScale = Vector3.one * (.6f + t*.9f);
                yield return null;
            }
            Destroy(effect.gameObject);
        }

        public override void OnNetworkDespawn()
        {
            StopAllCoroutines();
            foreach (LineRenderer effect in GetComponentsInChildren<LineRenderer>())
                Destroy(effect.gameObject);
            nextEffect = 0;
        }
    }
}
