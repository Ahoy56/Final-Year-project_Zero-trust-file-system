using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace FileStorageApp
{
    public partial class MainWindow : Window
    {
        private readonly string username;
        private readonly string userRole;

        private static readonly string storageDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            "FileStorageApp"
        );
// List of blocked file extensions for upload
        private static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".exe", ".sh", ".bat", ".dmg"
        };

        public MainWindow(string loggedInUsername, string loggedInRole)
        {
            InitializeComponent();
            username = loggedInUsername;
            userRole = loggedInRole;

            SetWelcomeText();
            ApplyPermissions();
            RefreshFiles();
            Status = string.Empty;
        }

       
        private string Status
        {
            set => StatusText.Text = value;
        }

        private void SetWelcomeText()
        {
            WelcomeText.Text = $"Welcome, {username}";
        }

       // upload button with added encryption
        private async void Upload_Click(object sender, RoutedEventArgs e)
        {
            Status = "";

            if (!CanUpload())
            {
                Status = "Upload blocked: you do not have permission.";
                return;
            }

            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel is null)
            {
                Status = "Upload blocked: window error.";
                return;
            }

            var files = await topLevel.StorageProvider.OpenFilePickerAsync(
                new FilePickerOpenOptions { AllowMultiple = false });

            if (files.Count == 0)
                return;
// Check file type and risk before saving
            var file = files[0];
            var extension = Path.GetExtension(file.Name);

            if (IsBlockedFileType(extension))
            {
                Status = "Upload blocked: file type not allowed.";
                return;
            }

            if (GetRiskScore("Upload", file.Name) >= 50)
            {
                Status = "Upload blocked: high risk.";
                return;
            }

            Directory.CreateDirectory(storageDir);
            var destPath = Path.Combine(storageDir, Path.GetFileName(file.Name));

            // Encrypt the uploaded file before saving
            using (var input = await file.OpenReadAsync())
            using (var output = File.Create(destPath))
            {
                FileEncryptor.Encrypt(input, output);
            }

            RefreshFiles();
            Status = "Upload successful (file encrypted).";
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            RefreshFiles();
            Status = "File list refreshed.";
        }

        private void RefreshFiles()
        {
            FileListBox.Items.Clear();
            Directory.CreateDirectory(storageDir);

            foreach (var file in Directory.GetFiles(storageDir))
                FileListBox.Items.Add(Path.GetFileName(file));
        }

      // button for oppening files with decryption
        private void Open_Click(object sender, RoutedEventArgs e)
        {
            Status = "";

            if (!CanOpen())
            {
                Status = "Open blocked: you do not have permission.";
                return;
            }

            if (FileListBox.SelectedItem is not string fileName)
            {
                Status = "Select a file first.";
                return;
            }

            var filePath = Path.Combine(storageDir, fileName);

            if (!File.Exists(filePath))
                return;

            try
            {
                // Decrypt the file into a temp file and open it
                string tempFile = Path.GetTempFileName();

                using (var input = File.OpenRead(filePath))
                using (var output = File.Create(tempFile))
                    FileEncryptor.Decrypt(input, output);

                Process.Start(new ProcessStartInfo
                {
                    FileName = tempFile,
                    UseShellExecute = true
                });

                Status = $"Opened (decrypted): {fileName}";
            }
            catch (Exception ex)
            {
                Status = $"Error opening file: {ex.Message}";
            }
        }
// button for deleting files with risk assessment
        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            Status = "";

            if (!CanDelete())
            {
                Status = "Delete blocked: only Admin can delete files.";
                return;
            }

            if (FileListBox.SelectedItem is not string fileName)
            {
                Status = "Select a file first.";
                return;
            }

            if (GetRiskScore("Delete", fileName) >= 50)
            {
                Status = "Delete blocked: high risk.";
                return;
            }

            var filePath = Path.Combine(storageDir, fileName);

            if (File.Exists(filePath))
            {
                File.Delete(filePath);
                RefreshFiles();
                Status = $"Deleted: {fileName}";
            }
        }

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            new LoginWindow().Show();
            Close();
        }
// Applies permissions to buttons based on user role
        private void ApplyPermissions()
        {
            UploadButton.IsVisible = CanUpload();
            OpenButton.IsVisible = CanOpen();
            RefreshButton.IsVisible = CanView();
            DeleteButton.IsVisible = CanDelete();
        }

        private static bool IsBlockedFileType(string extension) =>
            BlockedExtensions.Contains(extension);

        private int GetRiskScore(string action, string fileName)
        {
            int score = 0;
            if (action == "Upload" && !CanUpload()) score += 50;
            if (action == "Delete" && !CanDelete()) score += 50;
            if (IsBlockedFileType(Path.GetExtension(fileName))) score += 40;
            return score;
        }
// Permission checks based on user role
        private bool CanUpload() => userRole is "Admin" or "User";
        private bool CanOpen()   => userRole is "Admin" or "User" or "Viewer";
        private bool CanView()   => userRole is "Admin" or "User" or "Viewer";
        private bool CanDelete() => userRole == "Admin";
    }
}

