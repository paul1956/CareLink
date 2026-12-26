' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.IO.Compression
Imports System.Net
Imports System.Net.Http
Imports System.Text
Imports System.Text.Json
Imports System.Threading
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class Client2DownloadTests

    Private Shared Function CompressGzip(text As String) As Byte()
        Using output As New MemoryStream()
            Using compressor As New GZipStream(stream:=output,
                                               mode:=CompressionMode.Compress,
                                               leaveOpen:=True)
                Dim bytes As Byte() = Encoding.UTF8.GetBytes(s:=text)
                compressor.Write(buffer:=bytes, offset:=0, count:=bytes.Length)
            End Using
            Return output.ToArray()
        End Using
    End Function

    Private Shared Function CreateClient(httpClient As HttpClient) As Client2
        ' lang=json,strict
        Dim client As New Client2(serverRegion:=ServerLocation.US, httpClient) With {
            .TokenDataElement = "{""access_token"":""test-token""}".FromJson(Of JsonElement)()}
        Return client
    End Function

    Private Shared Function CreateTestDirectory() As String
        Dim folder As String = Path.Combine(Path.GetTempPath(), $"CareLinkDownloadTests-{Guid.NewGuid():N}")
        Directory.CreateDirectory(path:=folder)
        Return folder
    End Function

    Private Shared Function CreateZip() As Byte()
        Using output As New MemoryStream()
            Using archive As New ZipArchive(stream:=output, mode:=ZipArchiveMode.Create, leaveOpen:=True)
                Dim entry As ZipArchiveEntry = archive.CreateEntry(entryName:="bundle/payload.txt")
                Using writer As New StreamWriter(stream:=entry.Open(),
                                                 encoding:=New UTF8Encoding(encoderShouldEmitUTF8Identifier:=False))
                    writer.Write(value:="content")
                End Using
            End Using
            Return output.ToArray()
        End Using
    End Function

    <Fact>
    Public Async Function DownloadFileAsync_GzipJsonSavesJsonWithoutChangingZipPath() As Task
        Const json As String = "[{""name"":""title""}]"
        Dim folder As String = CreateTestDirectory()
        Try
            Dim zipPath As String = Path.Combine(folder, "Title.zip")
            File.WriteAllText(path:=zipPath, contents:="existing file")
            Using httpClient As New HttpClient(handler:=New PayloadHandler(payload:=CompressGzip(json)))
                Dim client As Client2 = CreateClient(httpClient)

                Await client.DownloadFileAsync(requestUri:="https://example.com/title", path:=zipPath,
                                               serverTimestampUtc:=Date.UtcNow)
            End Using

            File.ReadAllText(path:=Path.Combine(folder, "Title.json")).Should().Be(expected:=json)
            File.ReadAllText(path:=zipPath).Should().Be(expected:="existing file")
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Function

    <Fact>
    Public Async Function DownloadFileAsync_GzipWithoutJsonReportsFailure() As Task
        Dim folder As String = CreateTestDirectory()
        Try
            Dim zipPath As String = Path.Combine(folder, "Title.zip")
            Using httpClient As New HttpClient(handler:=New PayloadHandler(payload:=CompressGzip(text:="not json")))
                Dim client As Client2 = CreateClient(httpClient)
                Dim act As Func(Of Task) =
                    Function() client.DownloadFileAsync(requestUri:="https://example.com/title", path:=zipPath,
                                                        serverTimestampUtc:=Date.UtcNow)

                Await act.Should().ThrowAsync(Of JsonException)()
            End Using

            File.Exists(path:=Path.Combine(folder, "Title.json")).Should().BeFalse()
            File.Exists(path:=zipPath).Should().BeFalse()
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Function

    <Fact>
    Public Async Function DownloadFileAsync_RequiredJsonRejectsZipWithoutExtracting() As Task
        Dim folder As String = CreateTestDirectory()
        Try
            Dim filePath As String = Path.Combine(folder, "bundle.json")
            Using httpClient As New HttpClient(handler:=New PayloadHandler(payload:=CreateZip()))
                Dim client As Client2 = CreateClient(httpClient)
                Dim act As Func(Of Task) =
                    Function() client.DownloadFileAsync(requestUri:="https://example.com/text", path:=filePath,
                                                        serverTimestampUtc:=Date.UtcNow, requireJson:=True)
                Await act.Should().ThrowAsync(Of JsonException)()
            End Using
            File.Exists(path:=filePath).Should().BeFalse()
            Directory.Exists(path:=Path.Combine(folder, "bundle")).Should().BeFalse()
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Function

    <Fact>
    Public Async Function DownloadFileAsync_ZipStillExtractsAndWritesManifest() As Task
        Dim folder As String = CreateTestDirectory()
        Try
            Dim zipPath As String = Path.Combine(folder, "bundle.zip")
            Using httpClient As New HttpClient(handler:=New PayloadHandler(payload:=CreateZip()))
                Dim client As Client2 = CreateClient(httpClient)

                Await client.DownloadFileAsync(requestUri:="https://example.com/bundle.zip", path:=zipPath,
                                               serverTimestampUtc:=Date.UtcNow)
            End Using

            File.ReadAllText(path:=Path.Combine(folder, "bundle", "payload.txt")).Should().Be(expected:="content")
            File.Exists(path:=Path.Combine(folder, "bundle.manifest.json")).Should().BeTrue()
            File.Exists(path:=zipPath).Should().BeFalse()
        Finally
            Directory.Delete(path:=folder, recursive:=True)
        End Try
    End Function

    Private Class PayloadHandler
        Inherits HttpMessageHandler

        Private ReadOnly _payload As Byte()

        Public Sub New(payload As Byte())
            _payload = payload
        End Sub

        Protected Overrides Function SendAsync(request As HttpRequestMessage,
                                               cancellationToken As CancellationToken) As Task(Of HttpResponseMessage)
            Dim response As New HttpResponseMessage(statusCode:=HttpStatusCode.OK) With {
                .Content = New ByteArrayContent(content:=_payload)}
            Return Task.FromResult(result:=response)
        End Function

    End Class
End Class
