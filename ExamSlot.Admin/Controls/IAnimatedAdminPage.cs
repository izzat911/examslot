namespace ExamSlot.Admin.Controls;

/// <summary>
/// Implemented by all Admin Portal screens so page transitions can trigger
/// consistent staggered content reveal and counter animations.
/// </summary>
public interface IAnimatedAdminPage
{
    void PlayEntranceAnimations();
}
