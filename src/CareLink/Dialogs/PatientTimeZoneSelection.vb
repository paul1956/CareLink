' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Security
Imports System.Text.Json

Friend Module PatientTimeZoneSelection

    Private ReadOnly s_mappingPath As String =
        Path.Combine(Environment.GetFolderPath(folder:=Environment.SpecialFolder.LocalApplicationData),
                     "CareLink", "TimeZoneMappings.json")

    Private ReadOnly s_sessionMappings As New Dictionary(Of String, String)(Comparer)
    Private s_missingNameReported As Boolean
    Private s_saveDisabled As Boolean
    Private s_savedMappings As Dictionary(Of String, String)

    Private Sub EnsureMappingsLoaded(owner As Form)
        If s_savedMappings IsNot Nothing Then
            Return
        End If
        Try
            s_savedMappings = LoadTimeZoneMappings(path:=s_mappingPath)
        Catch ex As Exception When TypeOf ex Is IOException OrElse
                                   TypeOf ex Is UnauthorizedAccessException OrElse
                                   TypeOf ex Is SecurityException OrElse
                                   TypeOf ex Is JsonException
            s_savedMappings = New Dictionary(Of String, String)(Comparer)
            s_saveDisabled = True
            LogMessage(message:=$"Unable to load time-zone mappings: {ex.Message}", level:=LogLevel.ErrorLevel)
            Dim text As String =
                $"Saved time-zone mappings could not be loaded: {ex.Message}" &
                " Selections will be used for this session only; the existing file will not be replaced."
            MessageBox.Show(owner,
                            text,
                            caption:="Time-zone mappings unavailable",
                            buttons:=MessageBoxButtons.OK,
                            icon:=MessageBoxIcon.Warning)
        End Try
    End Sub

    Private Function ShowTimeZonePicker(owner As Form, timeZoneName As String) As TimeZoneInfo
        Using dialog As New Form With {
            .Text = "Select Patient Time Zone",
            .StartPosition = FormStartPosition.CenterParent,
            .MinimizeBox = False,
            .MaximizeBox = False,
            .ShowInTaskbar = False,
            .AutoScaleMode = AutoScaleMode.Font,
            .MinimumSize = New Size(width:=500, height:=270),
            .Size = New Size(width:=650, height:=310)}
            Using layout As New TableLayoutPanel With {
                .Dock = DockStyle.Fill,
                .Padding = New Padding(all:=12),
                .ColumnCount = 1,
                .RowCount = 4}
                layout.RowStyles.Add(rowStyle:=New RowStyle(sizeType:=SizeType.AutoSize))
                layout.RowStyles.Add(rowStyle:=New RowStyle(sizeType:=SizeType.AutoSize))
                layout.RowStyles.Add(rowStyle:=New RowStyle(sizeType:=SizeType.Percent, height:=100))
                layout.RowStyles.Add(rowStyle:=New RowStyle(sizeType:=SizeType.AutoSize))
                Dim description As New Label With {
                    .AutoSize = True,
                    .MaximumSize = New Size(width:=580, height:=0),
                    .Text = $"Server time zone: {timeZoneName}{Environment.NewLine}" &
                            "Choose the patient's location. Windows uses the date of each timestamp to select " &
                            "standard or daylight time, even if the zone ID says Standard Time. " &
                            "This choice applies to this server name for all patients. " &
                            "Cancel uses local time for this session."}
                Dim choices As New ComboBox With {
                    .Dock = DockStyle.Top,
                    .DropDownStyle = ComboBoxStyle.DropDownList,
                    .DisplayMember = NameOf(TimeZoneInfo.DisplayName),
                    .AccessibleName = "Patient time zone"}
                For Each zone As TimeZoneInfo In TimeZoneInfo.GetSystemTimeZones()
                    choices.Items.Add(item:=zone)
                Next
                Dim zoneNames As New Label With {
                    .AutoSize = True,
                    .MaximumSize = New Size(width:=580, height:=0),
                    .Text = "Select a location to see its standard and daylight names."}
                Dim buttons As New FlowLayoutPanel With {
                    .AutoSize = True,
                    .Dock = DockStyle.Fill,
                    .FlowDirection = FlowDirection.RightToLeft}
                Dim cancel As New Button With {
                    .Text = "Use local for now",
                    .AutoSize = True,
                    .DialogResult = DialogResult.Cancel}
                Dim selectButton As New Button With {
                    .Text = "Save selection",
                    .AutoSize = True,
                    .Enabled = False,
                    .DialogResult = DialogResult.OK}
                AddHandler choices.SelectedIndexChanged,
                    Sub()
                        Dim zone As TimeZoneInfo = TryCast(choices.SelectedItem, TimeZoneInfo)
                        selectButton.Enabled = zone IsNot Nothing
                        If zone IsNot Nothing Then
                            zoneNames.Text = $"Standard: {zone.StandardName}{Environment.NewLine}" &
                                             $"Daylight: {zone.DaylightName}"
                        End If
                    End Sub
                buttons.Controls.Add(value:=cancel)
                buttons.Controls.Add(value:=selectButton)
                layout.Controls.Add(control:=description, column:=0, row:=0)
                layout.Controls.Add(control:=choices, column:=0, row:=1)
                layout.Controls.Add(control:=zoneNames, column:=0, row:=2)
                layout.Controls.Add(control:=buttons, column:=0, row:=3)
                dialog.Controls.Add(value:=layout)
                dialog.AcceptButton = selectButton
                dialog.CancelButton = cancel
                If dialog.ShowDialog(owner) = DialogResult.OK Then
                    Return DirectCast(choices.SelectedItem, TimeZoneInfo)
                End If
            End Using
        End Using
        Return Nothing
    End Function

    Friend Function LoadTimeZoneMappings(path As String) As Dictionary(Of String, String)
        Dim json As String
        Try
            json = File.ReadAllText(path)
        Catch ex As FileNotFoundException
            Return New Dictionary(Of String, String)(Comparer)
        Catch ex As DirectoryNotFoundException
            Return New Dictionary(Of String, String)(Comparer)
        End Try
        Dim stored As Dictionary(Of String, String) =
            JsonSerializer.Deserialize(Of Dictionary(Of String, String))(json)
        Dim predicate As Func(Of KeyValuePair(Of String, String), Boolean) =
            Function(pair As KeyValuePair(Of String, String))
                Return String.IsNullOrWhiteSpace(value:=pair.Key) OrElse
                       String.IsNullOrWhiteSpace(value:=pair.Value)
            End Function

        If stored Is Nothing OrElse stored.Any(predicate) Then
            Throw New JsonException(message:="The time-zone mapping file contains an invalid mapping.")
        End If
        Try
            Return New Dictionary(Of String, String)(dictionary:=stored, Comparer)
        Catch ex As ArgumentException
            Throw New JsonException(message:="The time-zone mapping file contains duplicate names.",
                                    innerException:=ex)
        End Try
    End Function

    Friend Sub SaveTimeZoneMappings(path As String, mappings As Dictionary(Of String, String))
        Dim folder As String = IO.Path.GetDirectoryName(path)
        IO.Directory.CreateDirectory(path:=folder)
        Dim temporaryPath As String = IO.Path.Combine(folder, $"TimeZoneMappings-{Guid.NewGuid():N}.tmp")
        Try
            File.WriteAllText(path:=temporaryPath, contents:=mappings.ToJson())
            File.Move(sourceFileName:=temporaryPath, destFileName:=path, overwrite:=True)
        Finally
            If File.Exists(path:=temporaryPath) Then
                File.Delete(path:=temporaryPath)
            End If
        End Try
    End Sub

    Friend Function SelectPatientTimeZone(owner As Form, timeZoneName As String) As Boolean
        EnsureMappingsLoaded(owner)
        Dim selected As TimeZoneInfo = ShowTimeZonePicker(owner, timeZoneName)
        If selected Is Nothing Then
            Return False
        End If

        Dim name As String = timeZoneName.Trim()
        s_sessionMappings(key:=name) = selected.Id
        PumpTimeZoneInfo = selected
        If s_saveDisabled Then
            MessageBox.Show(owner,
                            text:="The selection will be used for this session only because " &
                                  "the saved time-zone mappings could not be loaded.",
                            caption:="Time-zone selection not saved",
                            buttons:=MessageBoxButtons.OK,
                            icon:=MessageBoxIcon.Warning)
        Else
            Dim updated As New Dictionary(Of String, String)(dictionary:=s_savedMappings, Comparer)
            updated(key:=name) = selected.Id
            Try
                SaveTimeZoneMappings(path:=s_mappingPath, mappings:=updated)
                s_savedMappings = updated
            Catch ex As Exception When TypeOf ex Is IOException OrElse
                                       TypeOf ex Is UnauthorizedAccessException OrElse
                                       TypeOf ex Is SecurityException
                LogMessage(message:=$"Unable to save time-zone mappings: {ex.Message}", level:=LogLevel.ErrorLevel)
                MessageBox.Show(owner,
                                text:=$"The selection will be used for this session only. " &
                                      $"Unable to save the mapping: {ex.Message}",
                                caption:="Time-zone selection not saved",
                                buttons:=MessageBoxButtons.OK,
                                icon:=MessageBoxIcon.Warning)
            End Try
        End If
        Return True
    End Function

    Friend Sub SetPatientTimeZone(owner As Form, timeZoneName As String)
        If String.IsNullOrWhiteSpace(value:=timeZoneName) Then
            PumpTimeZoneInfo = TimeZoneInfo.Local
            If Not s_missingNameReported Then
                s_missingNameReported = True
                MessageBox.Show(owner,
                                text:="The server did not provide a patient time zone. " &
                                       "Local time will be used; displayed times may be incorrect.",
                                caption:="Patient time zone unavailable",
                                buttons:=MessageBoxButtons.OK,
                                icon:=MessageBoxIcon.Warning)
            End If
            Return
        End If

        EnsureMappingsLoaded(owner)
        Dim mappings As IDictionary(Of String, String) =
            If(s_sessionMappings.ContainsKey(key:=timeZoneName.Trim()), s_sessionMappings, s_savedMappings)
        Dim zone As TimeZoneInfo = CalculateTimeZone(timeZoneName, mappings)
        If zone Is Nothing Then
            If Not SelectPatientTimeZone(owner, timeZoneName) Then
                s_sessionMappings(key:=timeZoneName.Trim()) = TimeZoneInfo.Local.Id
                PumpTimeZoneInfo = TimeZoneInfo.Local
            End If
        Else
            PumpTimeZoneInfo = zone
        End If
    End Sub

End Module
