using System;
using System.Data.SqlClient;
using System.Web;
using System.Web.Security;
using System.Web.UI;
using System.Web.UI.WebControls;
using ExtDataEntry.Models;

public partial class Reports1NF_RentInspectionFiles : Page
{
    private int inspectionID;

    protected override void OnInit(EventArgs e)
    {
        base.OnInit(e);

        int reportID, agreementID;
        if (!int.TryParse(Request.QueryString["rid"], out reportID)
            || !int.TryParse(Request.QueryString["aid"], out agreementID)
            || !int.TryParse(Request.QueryString["inspectionId"], out inspectionID))
            throw new HttpException(400, "Некоректні параметри перевірки");

        int reportDistrictID = -1;
        int reportOrganizationID = Reports1NFUtils.GetReportOrganizationId(reportID, ref reportDistrictID);
        int userOrganizationID = Utils.UserOrganizationID;
        bool belongsToUser = userOrganizationID > 0 && reportOrganizationID == userOrganizationID;
        if (!belongsToUser && (Roles.IsUserInRole(Utils.Report1NFSubmitterRole)
            || (Roles.IsUserInRole(Utils.RDAControllerRole) && Utils.RdaDistrictID != reportDistrictID)))
            throw new HttpException(403, "Доступ до перевірки заборонено");

        const string sql = @"SELECT 1
            FROM dbo.reports1nf_arenda_inspections i
            JOIN dbo.reports1nf_arenda a ON a.report_id = i.report_id AND a.id = i.arenda_id
            WHERE i.id = @id AND i.report_id = @rid AND i.arenda_id = @aid";
        using (var connection = Utils.ConnectToDatabase())
        using (var cmd = new SqlCommand(sql, connection))
        {
            cmd.Parameters.AddWithValue("@id", inspectionID);
            cmd.Parameters.AddWithValue("@rid", reportID);
            cmd.Parameters.AddWithValue("@aid", agreementID);
            if (cmd.ExecuteScalar() == null)
                throw new HttpException(404, "Перевірку не знайдено");
        }

        InspectionFileManager.SettingsEditing.AllowDelete = RentInspectionAttachments.CanEdit;
        InspectionFileManager.SettingsUpload.Enabled = RentInspectionAttachments.CanEdit;
    }

    protected void SelectAttachments(object sender, ObjectDataSourceSelectingEventArgs e)
    {
        e.InputParameters["inspectionID"] = inspectionID;
    }

    protected void WriteAttachment(object sender, ObjectDataSourceMethodEventArgs e)
    {
        if (!RentInspectionAttachments.CanEdit)
            throw new HttpException(403, "Редагування заборонено");

        e.InputParameters["inspectionID"] = inspectionID;
    }
}
