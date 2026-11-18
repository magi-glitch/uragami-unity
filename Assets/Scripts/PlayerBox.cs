using UnityEngine;

public class PlayerBox : MonoBehaviour
{
    // Update が呼ばれた回数を数える変数
    int updateCount = 0;

    // Start：遊び始めに 1 回だけ動く（最初の Update より前）
    void Start()
    {
        Debug.Log("はじめまして");
    }

    // Update：画面を 1 回描き直すたびに動く（1 秒に何十回も）
    void Update()
    {
        updateCount++;              // 回数を 1 増やす

        if (updateCount == 100)    // 100 回目かどうかを比べる
        {
            Debug.Log("100回目!");
        }
    }
}
