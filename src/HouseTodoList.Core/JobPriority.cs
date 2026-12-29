namespace HouseTodoList.Core;

/// <summary>How pressing a job is. The numbers are stored, and High sorts first.</summary>
public enum JobPriority
{
    // Medium is 0 on purpose: EF's "not set", the column's default and an unset value in code are then all Medium.
    High = -1,
    Medium = 0,
    Low = 1,
}
