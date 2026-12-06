<%@ Page Language="C#" MasterPageFile="~/Empty.master" CodeFile="RentInspectionFiles.aspx.cs"
    Inherits="Reports1NF_RentInspectionFiles" Title="Файли перевірки" %>
<%@ Register Assembly="DevExpress.Web.v20.1" Namespace="DevExpress.Web" TagPrefix="dx" %>

<asp:Content runat="server" ContentPlaceHolderID="MainContent">
    <asp:ObjectDataSource ID="InspectionAttachments" runat="server"
        TypeName="ExtDataEntry.Models.RentInspectionAttachments"
        SelectMethod="Select" InsertMethod="Insert" DeleteMethod="Delete"
        OnSelecting="SelectAttachments" OnInserting="WriteAttachment" OnDeleting="WriteAttachment">
        <SelectParameters>
            <asp:Parameter Name="inspectionID" Type="Int32" />
        </SelectParameters>
        <InsertParameters>
            <asp:Parameter Name="inspectionID" Type="Int32" />
            <asp:Parameter Name="Name" Type="String" />
            <asp:Parameter Name="Image" Type="Object" />
        </InsertParameters>
        <DeleteParameters>
            <asp:Parameter Name="inspectionID" Type="Int32" />
            <asp:Parameter Name="id" Type="String" />
        </DeleteParameters>
    </asp:ObjectDataSource>

    <dx:ASPxFileManager ID="InspectionFileManager" runat="server" DataSourceID="InspectionAttachments" Width="100%">
        <Settings RootFolder="~\" ThumbnailFolder="~\Thumb\RentInspection\" />
        <SettingsFileList>
            <ThumbnailsViewSettings ThumbnailSize="180px" />
        </SettingsFileList>
        <SettingsEditing AllowDownload="True" />
        <SettingsFolders Visible="False" />
        <SettingsToolbar ShowDownloadButton="True" ShowPath="False" />
        <SettingsUpload UseAdvancedUploadMode="True">
            <AdvancedModeSettings EnableMultiSelect="True" />
        </SettingsUpload>
        <SettingsDataSource FileBinaryContentFieldName="Image" IsFolderFieldName="IsFolder"
            KeyFieldName="ID" LastWriteTimeFieldName="LastModified" NameFieldName="Name"
            ParentKeyFieldName="ParentID" />
    </dx:ASPxFileManager>

    <br />
    <dx:ASPxButton ID="CloseInspectionFiles" runat="server" Text="Закрити" AutoPostBack="False">
        <ClientSideEvents Click="function(s, e) {
            if (window.parent.PopupRentInspectionFiles) window.parent.PopupRentInspectionFiles.Hide();
        }" />
    </dx:ASPxButton>
</asp:Content>
