' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Net
Imports System.Net.Http
Imports System.Reflection
Imports System.Text.Json
Imports System.Threading
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class DirectoryListerTests

    Private Const BindingAttr As BindingFlags =
        BindingFlags.Instance Or BindingFlags.NonPublic

    <Fact>
    Public Async Function ListDirectory_UsesCurrentTokenAndReturnsDirectChildren() As Task
        Dim html As String = "<html><body>" &
            "<a href='../'>Parent</a><a href='?sort=name'>Sort</a>" &
            "<a href='first%20bundle.zip'>First</a><a href='second.zip?x=1&amp;y=2'>Second</a>" &
            "<a href='subdir/'>Directory</a><a href='subdir/nested.zip'>Nested</a>" &
            "<a href='https://other.example/files/other.zip'>Other</a></body></html>"
        Dim handler As New ListingHandler(status:=HttpStatusCode.OK, content:=html, mediaType:="text/html")
        Using httpClient As New HttpClient(handler)
            ' lang=json,strict
            Dim client As New Client2(serverRegion:=ServerLocation.US, httpClient) With {
                .TokenDataElement = "{""access_token"":""test-token""}".FromJson(Of JsonElement)()}

            Dim entries As List(Of RemoteFile) =
                Await GetRemoteDirectoryContentsAsync(client, basePath:="https://example.com/files/")

            handler.RequestUri.Should().Be(expected:=New Uri(uriString:="https://example.com/files/"))
            handler.Authorization.Should().Be(expected:="Bearer test-token")
            httpClient.DefaultRequestHeaders.Authorization.Should().BeNull()

            Dim selector As Func(Of RemoteFile, String) =
                Function(entry As RemoteFile)
                    Return entry.Name
                End Function
            entries.Select(selector).Should().Equal("first%20bundle.zip",
                                                    "second.zip?x=1&y=2",
                                                    "subdir/")
            Dim selector1 As Func(Of RemoteFile, String) =
                Function(entry As RemoteFile)
                    Return entry.Type
                End Function
            entries.Select(selector:=selector1).Should().Equal("file",
                                                     "file",
                                                     "directory")
        End Using
    End Function

    <Fact>
    Public Async Function ListDirectory_EmptyHtmlReturnsNoEntries() As Task
        Dim handler As New ListingHandler(status:=HttpStatusCode.OK, content:="<html><body></body></html>",
                                          mediaType:="text/html")
        Using httpClient As New HttpClient(handler)
            ' lang=json,strict
            Dim client As New Client2(serverRegion:=ServerLocation.US, httpClient) With {
                .TokenDataElement = "{""access_token"":""test-token""}".FromJson(Of JsonElement)()}
            Dim entries As List(Of RemoteFile) =
                Await GetRemoteDirectoryContentsAsync(client, basePath:="https://example.com/files/")

            entries.Should().BeEmpty()
        End Using
    End Function

    <Fact>
    Public Async Function ListDirectory_PropagatesHttpFailure() As Task
        Dim handler As New ListingHandler(status:=HttpStatusCode.Forbidden,
                                          content:="Forbidden",
                                          mediaType:="text/plain")
        Using httpClient As New HttpClient(handler)
            ' lang=json,strict
            Dim client As New Client2(serverRegion:=ServerLocation.US, httpClient) With {
                .TokenDataElement = "{""access_token"":""test-token""}".FromJson(Of JsonElement)()}
            Dim act As Func(Of Task) =
                Async Function()
                    Await GetRemoteDirectoryContentsAsync(client, basePath:="https://example.com/files/")
                End Function

            Await act.Should().ThrowAsync(Of HttpRequestException)()
        End Using
    End Function

    <Fact>
    Public Async Function ListDirectory_RejectsUnsupportedResponseFormat() As Task
        Dim handler As New ListingHandler(status:=HttpStatusCode.OK, content:="{}", mediaType:="application/json")
        Using httpClient As New HttpClient(handler)
            ' lang=json,strict
            Dim client As New Client2(serverRegion:=ServerLocation.US, httpClient) With {
                .TokenDataElement = "{""access_token"":""test-token""}".FromJson(Of JsonElement)()}
            Dim act As Func(Of Task) =
                Async Function()
                    Await GetRemoteDirectoryContentsAsync(client, basePath:="https://example.com/files/")
                End Function

            Await act.Should().ThrowAsync(Of InvalidDataException)()
        End Using
    End Function

    Private Shared Function GetRemoteDirectoryContentsAsync(client As Client2,
                                                             basePath As String) As Task(Of List(Of RemoteFile))
        Dim method As MethodInfo = GetType(Client2).GetMethod(
            name:="GetRemoteDirectoryContentsAsync", BindingAttr)
        Return DirectCast(method.Invoke(obj:=client, parameters:=New Object() {basePath}), Task(Of List(Of RemoteFile)))
    End Function

    Private Class ListingHandler
        Inherits HttpMessageHandler

        Private ReadOnly _status As HttpStatusCode
        Private ReadOnly _content As String
        Private ReadOnly _mediaType As String

        Public Sub New(status As HttpStatusCode, content As String, mediaType As String)
            _status = status
            _content = content
            _mediaType = mediaType
        End Sub

        Public Property RequestUri As Uri
        Public Property Authorization As String

        Protected Overrides Function SendAsync(request As HttpRequestMessage,
                                               cancellationToken As CancellationToken) As Task(Of HttpResponseMessage)
            Me.RequestUri = request.RequestUri
            Me.Authorization = request.Headers.Authorization?.ToString()
            Dim response As New HttpResponseMessage(statusCode:=_status) With {
                .Content = New StringContent(content:=_content, encoding:=System.Text.Encoding.UTF8, mediaType:=_mediaType)}
            Return Task.FromResult(result:=response)
        End Function

    End Class
End Class
