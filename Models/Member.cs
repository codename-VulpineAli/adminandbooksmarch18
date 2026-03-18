namespace prjLibrarySystem.Models
{
    // Mirrors tblMembers:
    // MemberID (PK), UserID (FK), FullName, MemberType, CourseID (FK), YearLevelID (FK)
    public class Member
    {
        public int MemberID { get; set; }
        public string UserID { get; set; }
        public string FullName { get; set; }
        public string MemberType { get; set; }  // 'Student' or 'Teacher'

        // FK to tblCourses — used for INSERT/UPDATE. NULL for Teachers.
        public int? CourseID { get; set; }

        // Populated via JOIN tblCourses — used for display only. NULL for Teachers.
        public string CourseName { get; set; }

        // FK to tblYearLevels — used for INSERT/UPDATE. NULL for Teachers.
        public int? YearLevelID { get; set; }

        // Populated via JOIN tblYearLevels — used for display only. NULL for Teachers.
        public string YearLevelName { get; set; }

        public string Email { get; set; }
        public bool IsActive { get; set; }

        public bool IsStudent => MemberType == "Student";
        public bool IsTeacher => MemberType == "Teacher";
    }
}