using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using System.Collections;

public class SceneTransitionTrigger : NetworkBehaviour
{
    [Header("Scene Transition")]
    [SerializeField] private string sceneToLoad = "NetworkTest";
    [SerializeField] private float transitionDelay = 2f;

    [Header("CutsceneCamera")]
    [SerializeField] private Camera cutsceneCamera;
    [SerializeField] private float cameraMoveSpeed = 0.5f;
    [SerializeField] private float cameraMoveDuration = 8f;

    [Header("Character Positions")]
    [SerializeField] private Transform[] startPositions = new Transform[4];
    [SerializeField] private Transform[] targetPositions = new Transform[4];

    [Header("Cube Collision")]
    [SerializeField] private Collider cubeCollider;

    [Header("Movement")]
    [SerializeField] private float runSpeed = 8f;
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float pause = 1f;
    [SerializeField]
    [Range(0.1f, 0.9f)]
    private float runPortion = 0.65f;

    private bool cutsceneStarted = false;


    private void OnTriggerEnter(Collider other)
    {
        // only let the server handle the cutscene so it happens for everyone
        if (!IsServer)
            return;

        // prevent multiple players from triggering the cutscene
        if (cutsceneStarted)
            return;

        NetworkObject player = other.GetComponentInParent<NetworkObject>();

        if (player == null || !player.IsPlayerObject)
            return;

        // start the cutscene
        cutsceneStarted = true;
        StartCutsceneForEveryone();
        StartCoroutine(LoadNextScene());
    }


    private void StartCutsceneForEveryone()
    {
        var clients = new System.Collections.Generic.List<NetworkClient>(
            NetworkManager.Singleton.ConnectedClientsList
        );

        clients.Sort((a, b) => a.ClientId.CompareTo(b.ClientId));

        for (int i = 0; i < clients.Count && i < 4; i++)
        {
            ClientRpcParams rpcParams = new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new ulong[] { clients[i].ClientId }
                }
            };

            StartCutsceneClientRpc(i, rpcParams);
        }
    }


    [ClientRpc]
    private void StartCutsceneClientRpc(int playerIndex, ClientRpcParams rpcParams = default)
    {
        // get the local player
        NetworkObject localPlayer = NetworkManager.Singleton.LocalClient.PlayerObject;
        FirstPersonController controller = localPlayer.GetComponent<FirstPersonController>();
        CapsuleCollider playerCapsule = localPlayer.GetComponent<CapsuleCollider>();

        Physics.IgnoreCollision(playerCapsule, cubeCollider, true); // ignore collision with the cube behind the portal

        controller.DisableForCutscene(); // disable controls/camera/UI for that player

        // enable the cutscene camera
        cutsceneCamera.gameObject.SetActive(true);
        cutsceneCamera.enabled = true;

        // slowly move the camera during the cutscene
        StartCoroutine(MoveCutsceneCamera());

        // start this player's movement for the cutscene
        StartCoroutine(PlayCharacterMovement(
            localPlayer.transform,
            startPositions[playerIndex],
            targetPositions[playerIndex],
            controller
        ));
    }


    // moves the camera towards the portal during the cutscene
    private IEnumerator MoveCutsceneCamera()
    {
        float elapsed = 0f;

        // normalize so direction controls movement direction, not speed
        Vector3 cameraMoveDirection = new Vector3(0f, 0f, 1f);
        Vector3 direction = cameraMoveDirection.normalized;

        while (elapsed < cameraMoveDuration)
        {
            cutsceneCamera.transform.position += direction * cameraMoveSpeed * Time.deltaTime;

            elapsed += Time.deltaTime;
            yield return null;
        }
    }


    private IEnumerator PlayCharacterMovement(Transform player, Transform start, Transform target, FirstPersonController controller)
    {
        Vector3 startPosition = start.position;
        Vector3 targetPosition = target.position;

        // ensure the character is facing the portal
        Vector3 direction = targetPosition - startPosition;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
            player.rotation = Quaternion.LookRotation(direction);

        // calculate the height offset using the player's collider
        CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
        float bottomOffset = player.position.y - capsule.bounds.min.y;

        // adjust the start and target positions based on the collider height
        startPosition.y += bottomOffset;
        targetPosition.y += bottomOffset;

        // position the character at its starting position
        player.position = startPosition;

        // run towards the portal (interpolate)
        Vector3 runEndPosition = Vector3.Lerp(startPosition, targetPosition, runPortion);
        controller.SetCutsceneAnim(true, true);
        yield return MoveCharacter(player, startPosition, runEndPosition, runSpeed);

        // stop moving and play idle animation
        Rigidbody rb = player.GetComponent<Rigidbody>();
        controller.SetCutsceneAnim(false, false);
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        yield return new WaitForSeconds(pause);

        // walk the rest of the way into the portal
        controller.SetCutsceneAnim(true, false);
        yield return MoveCharacter(player, runEndPosition, targetPosition, walkSpeed);

        // re-enable collision with cube behind portal
        NetworkObject localPlayer = NetworkManager.Singleton.LocalClient.PlayerObject;
        CapsuleCollider playerCapsule = localPlayer.GetComponent<CapsuleCollider>();
        Physics.IgnoreCollision(playerCapsule, cubeCollider, false);
    }


    private IEnumerator MoveCharacter(Transform player, Vector3 start, Vector3 dest, float speed)
    {
        // while the player is still not at their destination
        while (Vector3.Distance(player.position, dest) > 0.01f)
        {
            player.position = Vector3.MoveTowards(player.position, dest, speed * Time.deltaTime);
            yield return null;
        }
        player.position = dest;
    }


    private IEnumerator LoadNextScene()
    {
        float totalDistance = 0f;

        Vector3 start = startPositions[0].position;
        Vector3 target = targetPositions[0].position;

        totalDistance = Vector3.Distance(start, target);

        float runDistance = totalDistance * runPortion;
        float walkDistance = totalDistance * (1f - runPortion);

        float cutsceneDuration = (runDistance / runSpeed) + pause + (walkDistance / walkSpeed);

        // wait for the character to enter the portal before loading the next scene
        yield return new WaitForSeconds(cutsceneDuration + transitionDelay);

        // load the next scene for everyone
        NetworkManager.Singleton.SceneManager.LoadScene(
            sceneToLoad,
            LoadSceneMode.Single
        );
    }
}
