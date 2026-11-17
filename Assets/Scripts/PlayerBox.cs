using UnityEngine;

public class PlayerBox : MonoBehaviour
{
    // Start：遊び始めに 1 回だけ動く（最初の Update より前）
    void Start()
    {
        Debug.Log("はじめまして");
    }

    // Update：画面を 1 回描き直すたびに動く（1 秒に何十回も）
    void Update()
    {
        Debug.Log("Update");
    }
}
