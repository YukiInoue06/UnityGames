using UnityEngine;

namespace ZombieGame
{
    /// <summary>ゾンビごとに、服の色、髪型、背の高さをランダムに変える。</summary>
    public class ZombieLook : MonoBehaviour
    {
        [SerializeField] private Transform body;
        [Tooltip("服と肌の色違い。この中から1つを全身に使う")]
        [SerializeField] private Material[] outfits;
        [Tooltip("髪型。この中から1つだけを表示する")]
        [SerializeField] private GameObject[] hairs;
        [SerializeField] private float minScale = 0.94f;
        [SerializeField] private float maxScale = 1.06f;

        private void Awake()
        {
            int hair = Random.Range(0, hairs.Length);
            for (int i = 0; i < hairs.Length; i++) hairs[i].SetActive(i == hair);

            Material outfit = outfits[Random.Range(0, outfits.Length)];
            foreach (Renderer part in body.GetComponentsInChildren<Renderer>()) part.sharedMaterial = outfit;

            // 足が地面から離れないように、原点が足元にある体の根元ごと拡大縮小する
            body.localScale = Vector3.one * Random.Range(minScale, maxScale);
        }
    }
}
