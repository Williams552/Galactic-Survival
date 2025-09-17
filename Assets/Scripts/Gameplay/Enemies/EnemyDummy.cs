using UnityEngine;
using System.Collections;

public class EnemyDummy : MonoBehaviour, IDamageable
{
    [SerializeField] private int maxHealth = 100;  // Máu tối đa của Dummy
    private int currentHealth;

    [SerializeField] private GameObject hitEffectPrefab; // Hiệu ứng trúng đạn (nếu có)
    [SerializeField] private bool immortal = false; // Biến cho phép không bị tổn thương

    private SpriteRenderer spriteRenderer;  // Để tắt/bật hình ảnh của Dummy
    private new Collider2D collider2D;  // Để vô hiệu hóa va chạm khi Dummy biến mất

    void Start()
    {
        // Đặt máu hiện tại bằng máu tối đa
        currentHealth = maxHealth;

        // Lấy các component để bật/tắt
        spriteRenderer = GetComponent<SpriteRenderer>();
        collider2D = GetComponent<Collider2D>();
    }

    // Hàm này sẽ được gọi khi Dummy bị bắn trúng
    public void TakeDamage(int damage)
    {
        // Kiểm tra nếu Dummy đang ở trạng thái bất tử thì không nhận sát thương
        if (immortal)
        {
            return;
        }

        currentHealth -= damage; // Giảm máu dựa trên sát thương nhận được
        Debug.Log("Enemy took damage. Current health: " + currentHealth);

        // Gọi hàm tạo hiệu ứng trúng đạn nếu có
        if (hitEffectPrefab != null)
        {
            Instantiate(hitEffectPrefab, transform.position, Quaternion.identity);
        }

        // Nếu máu về 0 hoặc âm, tạm thời ẩn đối tượng
        if (currentHealth <= 0)
        {
            StartCoroutine(RespawnAfterDelay(3f)); // Gọi hàm Coroutine để ẩn và hồi sinh sau 3 giây
        }
    }

    // Coroutine để tạm thời ẩn và sau đó hồi sinh Dummy
    private IEnumerator RespawnAfterDelay(float delay)
    {
        Debug.Log("Enemy has been destroyed. Respawning in " + delay + " seconds.");

        // Tắt các component để Dummy biến mất nhưng không tắt GameObject
        spriteRenderer.enabled = false;  // Ẩn hình ảnh
        collider2D.enabled = false;  // Vô hiệu hóa va chạm

        // Chờ trong khoảng thời gian `delay` (3 giây)
        yield return new WaitForSeconds(delay);

        // Hồi sinh Dummy sau khi hết thời gian chờ
        spriteRenderer.enabled = true;  // Hiển thị hình ảnh
        collider2D.enabled = true;  // Kích hoạt va chạm
        currentHealth = maxHealth; // Đặt lại máu đầy đủ
        Debug.Log("Enemy has respawned with full health.");
    }

    // Xử lý va chạm khi đạn bắn trúng
    private void OnTriggerEnter2D(Collider2D collision)
    {
        var proj = collision.GetComponent<BaseProjectile>();
        if (proj != null)
        {
            // Sát thương đã xử lý trong projectile (OnTriggerEnter) nên không cần gì thêm ở đây
        }
    }
}
