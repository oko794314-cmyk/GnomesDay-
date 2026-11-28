using UnityEngine;

namespace GnomesDay
{
    [RequireComponent(typeof(Camera))]
    public sealed class TrailFinish : MonoBehaviour
    {
        private Material grade;
        private Camera view;
        private static readonly int Bloom = Shader.PropertyToID("_BloomTex");
        private static readonly int Environment = Shader.PropertyToID("_Environment");

        private void OnEnable()
        {
            view = GetComponent<Camera>();
            view.allowHDR = true;
            Shader shader = Resources.Load<Shader>("TrailFinish");
            if (shader && shader.isSupported) grade = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        private void OnDisable()
        {
            if (grade) Destroy(grade);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (!grade || source.width < 8 || source.height < 8)
            {
                Graphics.Blit(source, destination);
                return;
            }

            int w = source.width / 4, h = source.height / 4;
            var small = RenderTexture.GetTemporary(w, h, 0, source.format);
            var blur = RenderTexture.GetTemporary(w, h, 0, source.format);
            small.filterMode = blur.filterMode = FilterMode.Bilinear;
            try
            {
                grade.SetFloat(Environment, TrailFrontEnd.BlocksGameplay ? 1f : Mathf.InverseLerp(.53f, .07f, view.backgroundColor.r));
                Graphics.Blit(source, small, grade, 0);
                Graphics.Blit(small, blur, grade, 1);
                grade.SetTexture(Bloom, blur);
                Graphics.Blit(source, destination, grade, 2);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(blur);
                RenderTexture.ReleaseTemporary(small);
            }
        }
    }
}
