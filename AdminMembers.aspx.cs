using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Web.UI;
using System.Web.UI.WebControls;
using prjLibrarySystem.Models;

namespace prjLibrarySystem
{
    public partial class AdminMembers : System.Web.UI.Page
    {
        private string SearchTerm
        {
            get { return ViewState["SearchTerm"] as string ?? ""; }
            set { ViewState["SearchTerm"] = value; }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (Session["UserID"] == null) { Response.Redirect("Login.aspx"); return; }
            string role = Session["Role"]?.ToString();
            if (role != "Admin" && role != "Super Admin") { Response.Redirect("MemberDashboard.aspx"); return; }

            // Render correct sidebar — red for Admin, blue for Super Admin
            litSidebar.Text = SidebarHelper.GetSidebar(role, "members");

            // Always reset the alert on every load
            lblStatusAlert.Visible = false;
            lblStatusAlert.Text = "";
            lblStatusAlert.CssClass = "alert d-none";

            if (!IsPostBack)
            {
                LoadCourseDropdown();
                LoadYearLevelDropdown();
                LoadMembers();
            }
        }

        // ============================================================
        // Populates ddlCourse from tblCourses (active only).
        // ============================================================
        private void LoadCourseDropdown()
        {
            try
            {
                DataTable dt = DatabaseHelper.ExecuteQuery(
                    "SELECT CourseID, CourseName FROM tblCourses WHERE IsActive = 1 ORDER BY CourseName",
                    new SqlParameter[0]);

                ddlCourse.Items.Clear();
                ddlCourse.Items.Add(new ListItem("-- Select Course --", ""));
                foreach (DataRow row in dt.Rows)
                    ddlCourse.Items.Add(new ListItem(row["CourseName"].ToString(), row["CourseID"].ToString()));
            }
            catch (Exception ex)
            {
                ScriptManager.RegisterStartupScript(this, GetType(), "courseErr",
                    $"alert('Error loading courses: {ex.Message}');", true);
            }
        }

        // ============================================================
        // Populates ddlYearLevel from tblYearLevels (active only).
        // Replaces the old hardcoded ParseYearLevel / YearLevelToText helpers.
        // ============================================================
        private void LoadYearLevelDropdown()
        {
            try
            {
                DataTable dt = DatabaseHelper.ExecuteQuery(
                    "SELECT YearLevelID, YearLevelName FROM tblYearLevels WHERE IsActive = 1 ORDER BY YearLevelID",
                    new SqlParameter[0]);

                ddlYearLevel.Items.Clear();
                ddlYearLevel.Items.Add(new ListItem("-- Select Year Level --", ""));
                foreach (DataRow row in dt.Rows)
                    ddlYearLevel.Items.Add(new ListItem(row["YearLevelName"].ToString(), row["YearLevelID"].ToString()));
            }
            catch (Exception ex)
            {
                ScriptManager.RegisterStartupScript(this, GetType(), "yearErr",
                    $"alert('Error loading year levels: {ex.Message}');", true);
            }
        }

        private void LoadMembers()
        {
            try
            {
                var parameters = new List<SqlParameter>();

                // JOIN tblCourses and tblYearLevels to get display names
                string query = @"
                    SELECT
                        m.MemberID,
                        m.FullName,
                        u.UserID            AS Username,
                        u.Email,
                        c.CourseName        AS Course,
                        y.YearLevelName     AS YearLevel,
                        m.MemberType        AS Role,
                        u.CreatedAt         AS RegistrationDate,
                        u.IsActive,
                        CASE WHEN u.IsActive = 1 THEN 'Active' ELSE 'Inactive' END AS Status
                    FROM tblMembers m
                    INNER JOIN tblUsers u ON m.UserID = u.UserID
                    LEFT JOIN tblCourses c    ON m.CourseID    = c.CourseID
                    LEFT JOIN tblYearLevels y ON m.YearLevelID = y.YearLevelID
                    WHERE u.Role = 'Member'";

                if (!string.IsNullOrEmpty(ddlMembershipType.SelectedValue))
                {
                    query += " AND m.MemberType = @MemberType";
                    parameters.Add(new SqlParameter("@MemberType", ddlMembershipType.SelectedValue));
                }
                if (!string.IsNullOrEmpty(SearchTerm))
                {
                    query += " AND (m.FullName LIKE @Search OR u.Email LIKE @Search OR u.UserID LIKE @Search)";
                    parameters.Add(new SqlParameter("@Search", "%" + SearchTerm + "%"));
                }
                if (!string.IsNullOrEmpty(ddlStatus.SelectedValue))
                {
                    query += " AND (CASE WHEN u.IsActive = 1 THEN 'Active' ELSE 'Inactive' END) = @Status";
                    parameters.Add(new SqlParameter("@Status", ddlStatus.SelectedValue));
                }

                query += " ORDER BY m.MemberType ASC, u.UserID ASC";

                DataTable dt = DatabaseHelper.ExecuteQuery(query, parameters.ToArray());
                gvMembers.DataSource = dt;
                gvMembers.DataBind();
                txtSearchMember.Text = SearchTerm;
            }
            catch (Exception ex)
            {
                gvMembers.DataSource = null;
                gvMembers.DataBind();
                ScriptManager.RegisterStartupScript(this, GetType(), "error",
                    $"alert('Error loading members: {ex.Message}');", true);
            }
        }

        protected void btnAddNewMember_Click(object sender, EventArgs e)
        {
            hfEditingMemberId.Value = "";
            txtUserId.Text = "";
            txtFullName.Text = "";
            txtEmail.Text = "";
            txtPassword.Text = "";
            ddlCourse.SelectedIndex = 0;
            ddlYearLevel.SelectedIndex = 0;
            txtUserId.ReadOnly = false;
            hfSelectedRole.Value = "Student";

            // Show both role buttons for new member
            btnStudentRole.Style["display"] = "block";
            btnTeacherRole.Style["display"] = "block";

            ScriptManager.RegisterStartupScript(this, GetType(), "resetRole",
                "selectMemberType('Student');", true);
            ScriptManager.RegisterStartupScript(this, GetType(), "showModal",
                "new bootstrap.Modal(document.getElementById('memberModal')).show();", true);
        }

        protected void btnSaveMember_Click(object sender, EventArgs e)
        {
            try
            {
                string memberType = hfSelectedRole.Value;
                if (memberType != "Student" && memberType != "Teacher")
                    memberType = "Student";

                string adminId = Session["UserID"]?.ToString() ?? "";
                string adminName = Session["FullName"]?.ToString() ?? "";

                if (!string.IsNullOrEmpty(hfEditingMemberId.Value))
                {
                    // ── Edit ──────────────────────────────────────────────────
                    int memberId = int.Parse(hfEditingMemberId.Value);

                    DataTable userDt = DatabaseHelper.ExecuteQuery(
                        "SELECT UserID FROM tblMembers WHERE MemberID = @MemberID",
                        new SqlParameter[] { new SqlParameter("@MemberID", memberId) });

                    if (userDt.Rows.Count == 0) throw new Exception("Member not found.");
                    string userId = userDt.Rows[0]["UserID"].ToString();

                    DatabaseHelper.ExecuteNonQuery(
                        "UPDATE tblUsers SET Email = @Email WHERE UserID = @UserID",
                        new SqlParameter[]
                        {
                            new SqlParameter("@Email",  txtEmail.Text),
                            new SqlParameter("@UserID", userId)
                        });

                    if (!string.IsNullOrEmpty(txtPassword.Text))
                        DatabaseHelper.ExecuteNonQuery(
                            "UPDATE tblUsers SET PasswordHash = @PasswordHash WHERE UserID = @UserID",
                            new SqlParameter[]
                            {
                                new SqlParameter("@PasswordHash", DatabaseHelper.HashPassword(txtPassword.Text)),
                                new SqlParameter("@UserID",       userId)
                            });

                    if (memberType == "Teacher")
                        // Teachers always have NULL CourseID and YearLevelID
                        DatabaseHelper.ExecuteNonQuery(
                            "UPDATE tblMembers SET FullName=@FullName, MemberType='Teacher', CourseID=NULL, YearLevelID=NULL WHERE MemberID=@MemberID",
                            new SqlParameter[]
                            {
                                new SqlParameter("@FullName", txtFullName.Text),
                                new SqlParameter("@MemberID", memberId)
                            });
                    else
                        // Students store CourseID and YearLevelID (integers from dropdowns)
                        DatabaseHelper.ExecuteNonQuery(
                            "UPDATE tblMembers SET FullName=@FullName, MemberType='Student', CourseID=@CourseID, YearLevelID=@YearLevelID WHERE MemberID=@MemberID",
                            new SqlParameter[]
                            {
                                new SqlParameter("@FullName",    txtFullName.Text),
                                new SqlParameter("@CourseID",    Convert.ToInt32(ddlCourse.SelectedValue)),
                                new SqlParameter("@YearLevelID", Convert.ToInt32(ddlYearLevel.SelectedValue)),
                                new SqlParameter("@MemberID",    memberId)
                            });

                    DatabaseHelper.WriteAuditLog(adminId, adminName, "EDIT_MEMBER", "tblMembers", memberId.ToString());
                }
                else
                {
                    // ── Add ───────────────────────────────────────────────────
                    string newUserId = txtUserId.Text.Trim();

                    DatabaseHelper.ExecuteNonQuery(
                        "INSERT INTO tblUsers (UserID, PasswordHash, Role, Email, IsActive) VALUES (@UserID, @PasswordHash, 'Member', @Email, 1)",
                        new SqlParameter[]
                        {
                            new SqlParameter("@UserID",       newUserId),
                            new SqlParameter("@PasswordHash", DatabaseHelper.HashPassword(txtPassword.Text)),
                            new SqlParameter("@Email",        txtEmail.Text)
                        });

                    if (memberType == "Teacher")
                        // Teachers: CourseID and YearLevelID stay NULL
                        DatabaseHelper.ExecuteNonQuery(
                            "INSERT INTO tblMembers (UserID, FullName, MemberType) VALUES (@UserID, @FullName, 'Teacher')",
                            new SqlParameter[]
                            {
                                new SqlParameter("@UserID",   newUserId),
                                new SqlParameter("@FullName", txtFullName.Text)
                            });
                    else
                        // Students: store IDs from dropdowns, not text
                        DatabaseHelper.ExecuteNonQuery(
                            "INSERT INTO tblMembers (UserID, FullName, MemberType, CourseID, YearLevelID) VALUES (@UserID, @FullName, 'Student', @CourseID, @YearLevelID)",
                            new SqlParameter[]
                            {
                                new SqlParameter("@UserID",      newUserId),
                                new SqlParameter("@FullName",    txtFullName.Text),
                                new SqlParameter("@CourseID",    Convert.ToInt32(ddlCourse.SelectedValue)),
                                new SqlParameter("@YearLevelID", Convert.ToInt32(ddlYearLevel.SelectedValue))
                            });

                    DatabaseHelper.WriteAuditLog(adminId, adminName, "ADD_MEMBER", "tblMembers", newUserId);
                }

                hfEditingMemberId.Value = "";
                LoadMembers();

                ScriptManager.RegisterStartupScript(this, GetType(), "closeModal",
                    "var m=bootstrap.Modal.getInstance(document.getElementById('memberModal'));if(m)m.hide();", true);
                ScriptManager.RegisterStartupScript(this, GetType(), "success",
                    "alert('Member saved successfully.');", true);
            }
            catch (Exception ex)
            {
                ScriptManager.RegisterStartupScript(this, GetType(), "error",
                    $"alert('Error saving member: {ex.Message}');", true);
            }
        }

        protected void btnSearchMember_Click(object sender, EventArgs e)
        {
            SearchTerm = txtSearchMember.Text.Trim();
            gvMembers.PageIndex = 0;
            LoadMembers();
        }

        protected void ddlMembershipType_SelectedIndexChanged(object sender, EventArgs e) { gvMembers.PageIndex = 0; LoadMembers(); }
        protected void ddlStatus_SelectedIndexChanged(object sender, EventArgs e) { gvMembers.PageIndex = 0; LoadMembers(); }

        protected void gvMembers_PageIndexChanging(object sender, GridViewPageEventArgs e)
        {
            gvMembers.PageIndex = e.NewPageIndex;
            LoadMembers();
        }

        protected void gvMembers_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            // Ignore built-in GridView commands
            if (e.CommandName == "Page" || e.CommandName == "Sort") return;

            try
            {
                int rowIndex = Convert.ToInt32(e.CommandArgument.ToString());
                string userId = gvMembers.DataKeys[rowIndex]["Username"].ToString();
                string memberId = gvMembers.DataKeys[rowIndex]["MemberID"].ToString();
                string adminId = Session["UserID"]?.ToString() ?? "";
                string adminName = Session["FullName"]?.ToString() ?? "";

                if (e.CommandName == "ToggleStatus")
                {
                    DataTable userDt = DatabaseHelper.ExecuteQuery(
                        "SELECT IsActive FROM tblUsers WHERE UserID = @UserID",
                        new SqlParameter[] { new SqlParameter("@UserID", userId) });

                    if (userDt.Rows.Count > 0)
                    {
                        int currentActive = Convert.ToInt32(userDt.Rows[0]["IsActive"]);
                        int newActive = currentActive == 1 ? 0 : 1;

                        // Block deactivation if member has active borrows
                        if (currentActive == 1)
                        {
                            int activeCount = Convert.ToInt32(DatabaseHelper.ExecuteScalar(
                                "SELECT COUNT(*) FROM tblTransactions WHERE MemberID = @MemberID AND Status = 'Active'",
                                new SqlParameter[] { new SqlParameter("@MemberID", memberId) }));

                            if (activeCount > 0)
                            {
                                ShowAlert("Cannot deactivate this member. They still have active borrow transactions.", "danger");
                                return;
                            }
                        }

                        DatabaseHelper.ExecuteNonQuery(
                            "UPDATE tblUsers SET IsActive = @IsActive WHERE UserID = @UserID",
                            new SqlParameter[]
                            {
                                new SqlParameter("@IsActive", newActive),
                                new SqlParameter("@UserID",   userId)
                            });
                        DatabaseHelper.WriteAuditLog(adminId, adminName,
                            newActive == 1 ? "ACTIVATE_MEMBER" : "DEACTIVATE_MEMBER", "tblUsers", userId);
                    }
                    LoadMembers();
                    return;
                }

                if (e.CommandName == "DeleteMember")
                {
                    int activeCount = Convert.ToInt32(DatabaseHelper.ExecuteScalar(
                        "SELECT COUNT(*) FROM tblTransactions WHERE MemberID = @MemberID AND Status = 'Active'",
                        new SqlParameter[] { new SqlParameter("@MemberID", memberId) }));

                    if (activeCount > 0)
                    {
                        ShowAlert("Cannot delete this member. They still have active borrow transactions.", "danger");
                        return;
                    }

                    DatabaseHelper.WriteAuditLog(adminId, adminName, "DELETE_MEMBER", "tblUsers", userId);
                    DatabaseHelper.ExecuteNonQuery("DELETE FROM tblUsers WHERE UserID = @UserID",
                        new SqlParameter[] { new SqlParameter("@UserID", userId) });

                    LoadMembers();
                    ScriptManager.RegisterStartupScript(this, GetType(), "success",
                        "alert('Member deleted successfully.');", true);
                    return;
                }

                if (e.CommandName == "EditMember")
                {
                    // Select CourseID and YearLevelID instead of Course text and YearLevel int
                    DataTable dt = DatabaseHelper.ExecuteQuery(@"
                        SELECT m.MemberID, m.FullName, m.MemberType, m.CourseID, m.YearLevelID,
                               u.UserID, u.Email
                        FROM tblMembers m
                        INNER JOIN tblUsers u ON m.UserID = u.UserID
                        WHERE u.UserID = @UserID",
                        new SqlParameter[] { new SqlParameter("@UserID", userId) });

                    if (dt.Rows.Count > 0)
                    {
                        DataRow row = dt.Rows[0];
                        string memberType = row["MemberType"].ToString();

                        txtUserId.Text = row["UserID"].ToString();
                        txtFullName.Text = row["FullName"].ToString();
                        txtEmail.Text = row["Email"].ToString();
                        txtPassword.Text = "";
                        hfEditingMemberId.Value = row["MemberID"].ToString();
                        lblRegisterTitle.Text = "Edit Member";
                        txtUserId.ReadOnly = true;
                        hfSelectedRole.Value = memberType;

                        if (memberType == "Teacher")
                        {
                            ddlCourse.SelectedIndex = 0;
                            ddlYearLevel.SelectedIndex = 0;
                            btnStudentRole.Style["display"] = "none";
                            btnTeacherRole.Style["display"] = "block";
                            ScriptManager.RegisterStartupScript(this, GetType(), "setType",
                                "selectMemberType('Teacher');", true);
                        }
                        else
                        {
                            // Set dropdowns by ID (integer) — no more text-to-int conversion needed
                            ddlCourse.SelectedValue = row["CourseID"] != DBNull.Value ? row["CourseID"].ToString() : "";
                            ddlYearLevel.SelectedValue = row["YearLevelID"] != DBNull.Value ? row["YearLevelID"].ToString() : "";
                            btnStudentRole.Style["display"] = "block";
                            btnTeacherRole.Style["display"] = "none";
                            ScriptManager.RegisterStartupScript(this, GetType(), "setType",
                                "selectMemberType('Student');", true);
                        }

                        ScriptManager.RegisterStartupScript(this, GetType(), "openModal",
                            "new bootstrap.Modal(document.getElementById('memberModal')).show();", true);
                    }
                }
            }
            catch (Exception ex)
            {
                ScriptManager.RegisterStartupScript(this, GetType(), "error",
                    $"alert('Error: {ex.Message}');", true);
            }
        }

        // Returns CSS class for the status badge in the grid
        protected string GetStatusBadgeClass(object statusObj) =>
            statusObj?.ToString() == "Active" ? "status-active" : "status-inactive";

        private void ShowAlert(string message, string type)
        {
            lblStatusAlert.Text = message;
            lblStatusAlert.CssClass = $"alert alert-{type}";
            lblStatusAlert.Visible = true;
            ScriptManager.RegisterStartupScript(this, GetType(), "hideAlert",
                $"setTimeout(function(){{ document.getElementById('{lblStatusAlert.ClientID}').style.display='none'; }}, 5000);", true);
        }

        private void ClearMemberForm()
        {
            txtUserId.Text = "";
            txtFullName.Text = "";
            txtEmail.Text = "";
            ddlCourse.SelectedIndex = 0;
            ddlYearLevel.SelectedIndex = 0;
            txtPassword.Text = "";
            hfEditingMemberId.Value = "";
        }

        // ParseYearLevel and YearLevelToText removed —
        // year levels now come from tblYearLevels so no manual
        // text-to-int or int-to-text conversion is needed anywhere.
    }
}

