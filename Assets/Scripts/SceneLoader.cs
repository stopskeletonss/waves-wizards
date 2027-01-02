using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;

public class SceneLoader : MonoBehaviour
{
    [Header("Loading Screen")]
    [SerializeField] private GameObject loadingScreen;
    [SerializeField] private TMP_Text loadingText;
    [SerializeField] private Slider progressBar;

    [Header("Animation")]
    [SerializeField] private float animationSpeed = 0.5f;

    private Coroutine loadingAnimation;
    private Coroutine progressAnimation;
    private Coroutine hideCoroutine;


    private void Awake()
    {
        DontDestroyOnLoad(gameObject); // don't destroy the object so the loading screen can be reused across scenes
        loadingScreen.SetActive(false); // hide the loading screen when the game first starts
    }


    public void ShowLoadingScreen()
    {
        // cancel any pending 'hide' from a previous scene
        if (hideCoroutine != null)
        {
            StopCoroutine(hideCoroutine);
            hideCoroutine = null;
        }
        loadingScreen.SetActive(true);

        // reset the progress bar whenever there's a new scene change
        if (progressBar != null)
            progressBar.value = 0f;

        // stop previously running animations so there isn't any overlap
        if (loadingAnimation != null)
            StopCoroutine(loadingAnimation);

        if (progressAnimation != null)
            StopCoroutine(progressAnimation);

        // start the loading text and progress bar animations
        loadingAnimation = StartCoroutine(AnimateLoadingText());
        progressAnimation = StartCoroutine(AnimateProgressBar());
    }


    public void HideLoadingScreen()
    {
        if (hideCoroutine != null)
            StopCoroutine(hideCoroutine);

        hideCoroutine = StartCoroutine(DelayedHideLoadingScreen());
    }


    private IEnumerator DelayedHideLoadingScreen()
    {
        // wait one additional second before hiding the loading screen
        yield return new WaitForSeconds(1f);

        // wait until the local player has spawned in the new scene
        NetworkObject localPlayer = null;

        while (NetworkManager.Singleton == null ||
               NetworkManager.Singleton.LocalClient == null ||
               NetworkManager.Singleton.LocalClient.PlayerObject == null)
        {
            yield return null;
        }

        localPlayer = NetworkManager.Singleton.LocalClient.PlayerObject;
        FirstPersonController controller = localPlayer.GetComponent<FirstPersonController>();

        // wait until the controller and its first-person camera are ready
        while (controller == null || controller.PlayerCamera == null)
        {
            yield return null;
            localPlayer = NetworkManager.Singleton.LocalClient.PlayerObject;

            if (localPlayer != null)
                controller = localPlayer.GetComponent<FirstPersonController>();
        }

        controller.RestoreAfterCutscene();
        yield return null;

        // stop both animations when loading is finished
        if (loadingAnimation != null)
            StopCoroutine(loadingAnimation);

        if (progressAnimation != null)
            StopCoroutine(progressAnimation);

        // set the progress bar to full before hiding the screen
        if (progressBar != null)
            progressBar.value = 1f;

        loadingScreen.SetActive(false);
        controller.EnablePlayerUI();
        hideCoroutine = null;
    }


    private IEnumerator AnimateLoadingText()
    {
        int dotCount = 0;

        // continuously add dots to the loading text as an animation
        while (true)
        {
            // only add 3 dots before removing them and starting over
            loadingText.text = "Loading" + new string('.', dotCount);
            dotCount = (dotCount + 1) % 4;

            yield return new WaitForSeconds(animationSpeed);
        }
    }


    private IEnumerator AnimateProgressBar()
    {
        float progress = 0f;

        // gradually fill the progress bar while the scene is loading but stop at 90% so it doesn't reach 100% before the scene is loaded
        while (progress < 0.9f)
        {
            progress += Time.deltaTime * 0.1f;

            if (progressBar != null)
                progressBar.value = Mathf.Min(progress, 0.9f);

            yield return null;
        }
    }
}
