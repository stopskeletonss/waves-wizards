using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;

public class SceneTransitionTrigger : MonoBehaviour
{
    [SerializeField] private string sceneToLoad = "NetworkTest";

    private void OnTriggerEnter(Collider other)
    {
        // only let the server handle the transition so it happens for everyone
        if (!NetworkManager.Singleton.IsServer)
            return;

        NetworkObject player = other.GetComponentInParent<NetworkObject>();

        if (player == null)
            return;

        // load the scene for everyone
        NetworkManager.Singleton.SceneManager.LoadScene(
            sceneToLoad,
            LoadSceneMode.Single
        );
    }
}
