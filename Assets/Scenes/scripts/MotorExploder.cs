using UnityEngine;
using System.Collections.Generic;

[ExecuteAlways]
public class MotorExploder : MonoBehaviour
{
    [System.Serializable]
    public class Part
    {
        public Transform partTransform;
        public Vector3 explodedLocalOffset;
        [HideInInspector] public Vector3 originalLocalPos;
    }

    public Transform partsRoot; // <- NOVO: arraste aqui o objeto que contém as peças de verdade
    public List<Part> parts = new List<Part>();
    public float explodeSpeed = 3f;
    public float explodeDistance = 0.3f;
    private bool exploded = false;

    [ContextMenu("Auto Popular Peças")]
    void AutoPopulate()
    {
        parts.Clear();
        Transform root = partsRoot != null ? partsRoot : transform; // usa partsRoot se preenchido, senão usa o próprio objeto
        Vector3 center = GetBoundsCenter(root);

        foreach (Transform child in root)
        {
            Part p = new Part();
            p.partTransform = child;
            p.originalLocalPos = child.localPosition;

            Vector3 dir = (child.position - center).normalized;
            if (dir == Vector3.zero) dir = Random.onUnitSphere;

            p.explodedLocalOffset = dir * explodeDistance;
            parts.Add(p);
        }
    }

    Vector3 GetBoundsCenter(Transform root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return root.position;

        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b.center;
    }

    void Start()
    {
        if (parts.Count == 0) AutoPopulate();
    }

    public void ToggleExplode()
    {
        exploded = !exploded;
    }

    void Update()
    {
        foreach (var p in parts)
        {
            Vector3 target = exploded
                ? p.originalLocalPos + p.explodedLocalOffset
                : p.originalLocalPos;

            p.partTransform.localPosition = Vector3.Lerp(
                p.partTransform.localPosition, target, Time.deltaTime * explodeSpeed);
        }
    }
}