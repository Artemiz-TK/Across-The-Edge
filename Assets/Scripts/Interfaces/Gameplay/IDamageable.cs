public interface IDamageable<TTarget> where TTarget : class
{
    int Damage { get; }
    bool TryApplyDamage(TTarget source, int damage, out int remainingHealth);
}
