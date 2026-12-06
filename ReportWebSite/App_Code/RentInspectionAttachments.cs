using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Web.Security;

namespace ExtDataEntry.Models
{
    public static class RentInspectionAttachments
    {
        public static bool CanEdit
        {
            get { return Roles.IsUserInRole(Utils.AdministratorRole) || Roles.IsUserInRole(Utils.RentInspectionsRole); }
        }

        private static string GetFolder(int inspectionID)
        {
            return Path.Combine(LLLLhotorowUtils.ImgFreeSquareRootFolder,
                "reports1nf_arenda_inspection_attachfiles", inspectionID.ToString(CultureInfo.InvariantCulture));
        }

        private static string GetFilePath(int inspectionID, int attachmentID)
        {
            return Path.Combine(GetFolder(inspectionID), attachmentID.ToString(CultureInfo.InvariantCulture));
        }

        public static IEnumerable<FileAttachment> Select(int inspectionID)
        {
            yield return new FileAttachment
            {
                ID = @"\ROOT", ParentID = @"\NONE", IsFolder = true, Name = @"~\",
            };

            const string sql = @"SELECT id, file_name, file_ext, modify_date
                FROM dbo.reports1nf_arenda_inspection_attachfiles
                WHERE inspection_id = @inspection_id ORDER BY id";
            using (var connection = Utils.ConnectToDatabase())
            using (var cmd = new SqlCommand(sql, connection))
            {
                cmd.Parameters.AddWithValue("@inspection_id", inspectionID);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        int id = reader.GetInt32(0);
                        byte[] content = LLLLhotorowUtils.Read(GetFilePath(inspectionID, id), connection);
                        if (content.Length == 0)
                            continue;

                        yield return new FileAttachment
                        {
                            ID = id.ToString(CultureInfo.InvariantCulture),
                            ParentID = @"\ROOT",
                            Name = reader.GetString(1) + reader.GetString(2),
                            Image = content,
                            LastModified = reader.GetDateTime(3),
                        };
                    }
                }
            }
        }

        public static void Insert(int inspectionID, string Name, byte[] Image)
        {
            string safeName = Path.GetFileName(Name);
            if (string.IsNullOrWhiteSpace(safeName) || Image == null || Image.Length == 0)
                throw new ArgumentException("A file name and content are required");

            const string sql = @"INSERT INTO dbo.reports1nf_arenda_inspection_attachfiles
                    (inspection_id, file_name, file_ext, modify_date, modified_by)
                OUTPUT INSERTED.id
                VALUES (@inspection_id, @file_name, @file_ext, @modify_date, @modified_by)";
            using (var connection = Utils.ConnectToDatabase())
            using (var transaction = connection.BeginTransaction())
            using (var cmd = new SqlCommand(sql, connection, transaction))
            {
                var user = Membership.GetUser();
                cmd.Parameters.AddWithValue("@inspection_id", inspectionID);
                cmd.Parameters.AddWithValue("@file_name", Path.GetFileNameWithoutExtension(safeName));
                cmd.Parameters.AddWithValue("@file_ext", Path.GetExtension(safeName));
                cmd.Parameters.AddWithValue("@modify_date", DateTime.Now);
                cmd.Parameters.AddWithValue("@modified_by", user == null ? string.Empty : user.UserName);
                int attachmentID = (int)cmd.ExecuteScalar();
                string path = GetFilePath(inspectionID, attachmentID);
                try
                {
                    LLLLhotorowUtils.Write(path, Image, connection, transaction);
                }
                catch
                {
                    LLLLhotorowUtils.Delete(path, connection, transaction);
                    throw;
                }
                transaction.Commit();
            }
        }

        public static void Delete(int inspectionID, string id)
        {
            int attachmentID;
            if (!int.TryParse(id, out attachmentID))
                throw new ArgumentException("Invalid attachment ID", "id");

            const string sql = @"DELETE FROM dbo.reports1nf_arenda_inspection_attachfiles
                WHERE id = @id AND inspection_id = @inspection_id";
            using (var connection = Utils.ConnectToDatabase())
            using (var transaction = connection.BeginTransaction())
            using (var cmd = new SqlCommand(sql, connection, transaction))
            {
                cmd.Parameters.AddWithValue("@id", attachmentID);
                cmd.Parameters.AddWithValue("@inspection_id", inspectionID);
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException("Attachment was not found");

                LLLLhotorowUtils.Delete(GetFilePath(inspectionID, attachmentID), connection, transaction);
                transaction.Commit();
            }
        }

        public static void DeleteFiles(int inspectionID)
        {
            LLLLhotorowUtils.DeleteAll(GetFolder(inspectionID), null);
        }
    }
}
