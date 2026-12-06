using System;
using System.Data.SqlClient;
using System.Globalization;
using System.Web.UI;
using System.Web.UI.WebControls;
using DevExpress.Web;
using DevExpress.Web.Data;

public partial class RentInspections : UserControl
{
    public int ReportId { get; set; }
    public int AgreementId { get; set; }
    public bool CanEdit { get; set; }
    public Action<ASPxDataInitNewRowEventArgs> FillDefaults { get; set; }

    protected override void OnPreRender(EventArgs e)
    {
        var actions = (GridViewCommandColumn)Grid.Columns["Actions"];
        actions.ShowNewButton = actions.ShowEditButton = actions.ShowDeleteButton = CanEdit;
        actions.ShowNewButtonInHeader = CanEdit;
        Grid.JSProperties["cpActUrl"] = "OrgRentAgreement.aspx?rid=" + ReportId + "&aid=" + AgreementId + "&inspectionAct=";
        Grid.JSProperties["cpFilesUrl"] = ResolveUrl("~/Reports1NF/RentInspectionFiles.aspx")
            + "?rid=" + ReportId + "&aid=" + AgreementId + "&inspectionId=";
        base.OnPreRender(e);
    }

    protected void BindInspectionFilesButton(object sender, EventArgs e)
    {
        var button = (ASPxButton)sender;
        var container = (GridViewBaseRowTemplateContainer)button.NamingContainer;
        button.Visible = !Grid.IsNewRowEditing && container.KeyValue is int;
        if (button.Visible)
        {
            string id = ((int)container.KeyValue).ToString(CultureInfo.InvariantCulture);
            button.ClientSideEvents.Click = "function(s, e) { openRentInspectionFiles(" + id + "); }";
        }
    }

    protected void InitInspection(object sender, ASPxDataInitNewRowEventArgs e)
    {
        if (CanEdit) FillDefaults(e);
    }

    protected void InitInspectionEditor(object sender, ASPxGridViewEditorEventArgs e)
    {
        if (e.Column.FieldName == "rent_arrears_total")
            e.Editor.CssClass += " rent-inspection-arrears";

        if (e.Column.FieldName != "warning")
            return;

        var editor = (ASPxComboBox)e.Editor;
        editor.Items.Add(RentInspectionAct.NoViolationsWarning, RentInspectionAct.NoViolationsWarning);
        editor.Items.Add(RentInspectionAct.ArrearsWarning, RentInspectionAct.ArrearsWarning);
        editor.JSProperties["cpArrearsWarning"] = RentInspectionAct.ArrearsWarning;

        if (!Grid.IsNewRowEditing)
        {
            var savedWarning = Grid.GetRowValues(e.VisibleIndex, "warning") as string;
            if (!string.IsNullOrEmpty(savedWarning) && editor.Items.FindByValue(savedWarning) == null)
                editor.Items.Add(savedWarning, savedWarning);
        }
    }

    private void AddScope(SqlCommand cmd)
    {
        cmd.Parameters.AddWithValue("@rid", ReportId);
        cmd.Parameters.AddWithValue("@aid", AgreementId);
    }

    protected void SelectInspection(object sender, SqlDataSourceSelectingEventArgs e)
    {
        AddScope((SqlCommand)e.Command);
    }

    protected void WriteInspection(object sender, SqlDataSourceCommandEventArgs e)
    {
        if (!CanEdit)
            throw new System.Web.HttpException(403, "Редагування заборонено");

        var command = (SqlCommand)e.Command;
        if (command.Parameters.Contains("@rent_arrears_total")
            && command.Parameters["@warning"].Value as string != RentInspectionAct.ArrearsWarning)
            command.Parameters["@rent_arrears_total"].Value = DBNull.Value;

        AddScope(command);
    }

    protected void InspectionDeleted(object sender, SqlDataSourceStatusEventArgs e)
    {
        if (e.Exception == null && e.AffectedRows > 0)
            ExtDataEntry.Models.RentInspectionAttachments.DeleteFiles((int)e.Command.Parameters["@id"].Value);
    }
}
