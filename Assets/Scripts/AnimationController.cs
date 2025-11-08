using UnityEngine;

public class AnimationController : MonoBehaviour
{
    [SerializeField] private SPUM_Prefabs spumPrefab;


    private void Start()
    {
        spumPrefab.OverrideControllerInit();
    }


    public void SetAnimation(AnimationState state)
    {
        switch (state)
        {
            case AnimationState.Idle:
                spumPrefab.PlayAnimation(PlayerState.IDLE, 0);
                break;
            case AnimationState.Walk:
            //TODO: update animation speed
            case AnimationState.Run:
                //TODO: update animation speed
                spumPrefab.PlayAnimation(PlayerState.MOVE, 0);
                break;
            case AnimationState.Attack:
                spumPrefab.PlayAnimation(PlayerState.ATTACK, 0);
                break;
            case AnimationState.Death:
            default:
                spumPrefab.PlayAnimation(PlayerState.DEATH, 0);
                break;
        }
    }

    public void SetCharacterSide(bool isLeft)
    {
        var localScale = transform.localScale;
        localScale.x = isLeft ? -Mathf.Abs(localScale.x) : Mathf.Abs(localScale.x);
        transform.localScale = localScale;
    }
}

public enum AnimationState
{
    Idle,
    Walk,
    Run,
    Attack,
    Death
}