using UnityEngine;

[CreateAssetMenu(fileName = "WaveSet", menuName = "Waves/Wave Set", order = 1)]
public class WaveSet : ScriptableObject
{
    [Tooltip("Danh sách các wave sẽ được chạy theo thứ tự trong SpawnPoint")] 
    public WaveData[] waves;

    [Tooltip("Thời gian nghỉ giữa các wave (giây)")] 
    public float waveInterval = 10f;
}
