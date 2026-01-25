using System;
using UnityEngine;
using UnityEngine.Events;
using Random = UnityEngine.Random;

namespace Utils
{
    public class FunctionCaller : MonoBehaviour
    {
        public AudioSource footstepSource;
        public AudioClip footstepClip;
        public void CallFunction()
        {
            footstepSource.pitch = Random.Range(0.9f, 1.1f);
            footstepSource.PlayOneShot(footstepClip);
        }
    }
}