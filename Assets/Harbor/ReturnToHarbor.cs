using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rivals.Harbor
{
    [RequireComponent(typeof(Button))]
    public sealed class ReturnToHarbor : MonoBehaviour
    {
        private void Awake() => GetComponent<Button>().onClick.AddListener(Return);

        private void Return()
        {
            GetComponent<Button>().interactable = false;
            SceneManager.LoadSceneAsync(HarborMenu.HarborScene);
        }
    }
}
