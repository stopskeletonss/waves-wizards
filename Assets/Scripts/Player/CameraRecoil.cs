using UnityEngine;

public class CameraRecoil : MonoBehaviour
{
    [Header("Recoil")]
    public float verticalRecoil = 3f;
    public float horizontalRecoil = 1f;

    [Header("Smoothing")]
    public float kickSmoothTime = 0.05f;
    public float recTime = 0.2f;

    [Header("Limits")]
    public float maxVerticalRecoil = 10f;
    public float maxHorizontalRecoil = 5f;

    private float targetPitch;
    private float targetYaw;

    private float currentPitch;
    private float currentYaw;

    private float pitchVel;
    private float yawVel;

    private float recPitchVel;
    private float recYawVel;

    private Quaternion startingRot;


    private void Awake()
    {
        startingRot = transform.localRotation;
    }


    public void AddRecoil()
    {
        targetPitch += verticalRecoil; // add upward recoil
        targetYaw += Random.Range(-horizontalRecoil, horizontalRecoil); // add a small random horizontal recoil

        // prevent recoil from accumulating indefinitely
        targetPitch = Mathf.Clamp(targetPitch, 0f, maxVerticalRecoil);
        targetYaw = Mathf.Clamp(targetYaw, -maxHorizontalRecoil, maxHorizontalRecoil);
    }


    private void Update()
    {
        // smoothly move towards recoil target
        currentPitch = Mathf.SmoothDamp(currentPitch, targetPitch, ref pitchVel, kickSmoothTime);
        currentYaw = Mathf.SmoothDamp(currentYaw, targetYaw, ref yawVel, kickSmoothTime);

        // gradually recover from recoil
        targetPitch = Mathf.SmoothDamp(targetPitch, 0f, ref recPitchVel, recTime);
        targetYaw = Mathf.SmoothDamp(targetYaw, 0f, ref recYawVel, recTime);

        // negative x rotation makes the camera look upward
        transform.localRotation = startingRot * Quaternion.Euler(-currentPitch, currentYaw, 0f);
    }
}
