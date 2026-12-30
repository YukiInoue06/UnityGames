using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ZombieGame
{
    /// <summary>1人ごとに、体つき、服の色、背の高さをランダムに変える。</summary>
    public class BodyLook : MonoBehaviour
    {
        [Serializable]
        private struct Body
        {
            [Tooltip("体の形。骨の並びはすべての体で同じにしておく")]
            public Mesh mesh;
            public bool isWoman;
            [Tooltip("この体に使う、服と肌と髪の色違い")]
            public Material[] outfits;
        }

        [Tooltip("足元に原点がある体の根元")]
        [SerializeField] private Transform body;
        [SerializeField] private SkinnedMeshRenderer model;
        [SerializeField] private Body[] bodies;
        [SerializeField] private float minScale = 0.94f;
        [SerializeField] private float maxScale = 1.06f;

        public bool IsWoman { get; private set; }

        /// <summary>今の体つきと服が、それぞれ何番目か。</summary>
        public int Index { get; private set; }
        public int Outfit { get; private set; }

        private void Awake()
        {
            int index = Random.Range(0, bodies.Length);
            Become(index, Random.Range(0, bodies[index].outfits.Length));

            // 足が地面から離れないように、原点が足元にある体の根元ごと拡大縮小する
            body.localScale = Vector3.one * Random.Range(minScale, maxScale);
        }

        public void Become(int index, int outfit)
        {
            Index = index;
            Outfit = outfit;
            IsWoman = bodies[index].isWoman;
            model.sharedMesh = bodies[index].mesh;
            model.sharedMaterial = bodies[index].outfits[outfit];
        }
    }
}
