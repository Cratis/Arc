// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Build.Framework;

namespace Cratis.Arc.Screenplay.Embedded.for_DocumentGeneration.given;

/// <summary>
/// A build engine that records what a task said to it.
/// </summary>
/// <remarks>
/// MSBuild hands a task the engine, so specifying a task means standing in for one. Recording rather than
/// asserting keeps what was reported available to the specification, which is the half that knows what should
/// have been said.
/// </remarks>
public class a_build : IBuildEngine8
{
    /// <summary>
    /// Gets everything the task reported as an error.
    /// </summary>
    public List<BuildErrorEventArgs> Errors { get; } = [];

    /// <summary>
    /// Gets everything the task reported as a warning.
    /// </summary>
    public List<BuildWarningEventArgs> Warnings { get; } = [];

    /// <summary>
    /// Gets everything the task reported as a message.
    /// </summary>
    public List<BuildMessageEventArgs> Messages { get; } = [];

    /// <summary>
    /// Gets the warning codes the build promotes to errors, as MSBuild does for WarningsAsErrors.
    /// </summary>
    public HashSet<string> WarningsAsErrors { get; } = [];

    /// <inheritdoc/>
    public bool ContinueOnError => false;

    /// <inheritdoc/>
    public int LineNumberOfTaskNode => 0;

    /// <inheritdoc/>
    public int ColumnNumberOfTaskNode => 0;

    /// <inheritdoc/>
    public string ProjectFileOfTaskNode => "specification.csproj";

    /// <inheritdoc/>
    public bool BuildProjectFile(
        string projectFileName,
        string[] targetNames,
        System.Collections.IDictionary globalProperties,
        System.Collections.IDictionary targetOutputs) => true;

    /// <summary>
    /// Test double for LogCustomEvent.
    /// </summary>
    /// <param name="e">The e argument.</param>
    public void LogCustomEvent(CustomBuildEventArgs e)
    {
    }

    /// <summary>
    /// Test double for LogErrorEvent.
    /// </summary>
    /// <param name="e">The e argument.</param>
    public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e);

    /// <summary>
    /// Test double for LogMessageEvent.
    /// </summary>
    /// <param name="e">The e argument.</param>
    public void LogMessageEvent(BuildMessageEventArgs e) => Messages.Add(e);

    /// <summary>
    /// Test double for LogWarningEvent.
    /// </summary>
    /// <param name="e">The e argument.</param>
    public void LogWarningEvent(BuildWarningEventArgs e) => Warnings.Add(e);

    /// <summary>
    /// Test double for ShouldTreatWarningAsError.
    /// </summary>
    /// <param name="warningCode">The warningCode argument.</param>
    /// <returns>The result.</returns>
    public bool ShouldTreatWarningAsError(string warningCode) => WarningsAsErrors.Contains(warningCode);

    /// <summary>
    /// Test double for IsRunningMultipleNodes.
    /// </summary>
    /// <returns>The result.</returns>
    public bool IsRunningMultipleNodes => false;

    /// <summary>
    /// Test double for BuildProjectFilesInParallel.
    /// </summary>
    /// <param name="projectFileNames">The projectFileNames argument.</param>
    /// <param name="targetNames">The targetNames argument.</param>
    /// <param name="globalProperties">The globalProperties argument.</param>
    /// <param name="targetOutputsPerProject">The targetOutputsPerProject argument.</param>
    /// <param name="toolsVersion">The toolsVersion argument.</param>
    /// <param name="useResultsCache">The useResultsCache argument.</param>
    /// <param name="unloadProjectsOnCompletion">The unloadProjectsOnCompletion argument.</param>
    /// <returns>The result.</returns>
    public bool BuildProjectFilesInParallel(string[] projectFileNames, string[] targetNames, System.Collections.IDictionary[] globalProperties, System.Collections.IDictionary[] targetOutputsPerProject, string[] toolsVersion, bool useResultsCache, bool unloadProjectsOnCompletion) => true;

    /// <summary>
    /// Test double for BuildProjectFilesInParallel.
    /// </summary>
    /// <param name="projectFileNames">The projectFileNames argument.</param>
    /// <param name="targetNames">The targetNames argument.</param>
    /// <param name="globalProperties">The globalProperties argument.</param>
    /// <param name="removeGlobalProperties">The removeGlobalProperties argument.</param>
    /// <param name="toolsVersion">The toolsVersion argument.</param>
    /// <param name="returnTargetOutputs">The returnTargetOutputs argument.</param>
    /// <returns>The result.</returns>
    public BuildEngineResult BuildProjectFilesInParallel(string[] projectFileNames, string[] targetNames, System.Collections.IDictionary[] globalProperties, IList<string>[] removeGlobalProperties, string[] toolsVersion, bool returnTargetOutputs) => new(true, []);

    /// <summary>
    /// Test double for Reacquire.
    /// </summary>
    public void Reacquire()
    {
    }

    /// <summary>
    /// Test double for Yield.
    /// </summary>
    public void Yield()
    {
    }

    /// <summary>
    /// Test double for GetRegisteredTaskObject.
    /// </summary>
    /// <param name="key">The key argument.</param>
    /// <param name="lifetime">The lifetime argument.</param>
    /// <returns>The result.</returns>
    public object? GetRegisteredTaskObject(object key, RegisteredTaskObjectLifetime lifetime) => null;

    /// <summary>
    /// Test double for RegisterTaskObject.
    /// </summary>
    /// <param name="key">The key argument.</param>
    /// <param name="obj">The obj argument.</param>
    /// <param name="lifetime">The lifetime argument.</param>
    /// <param name="allowEarlyCollection">The allowEarlyCollection argument.</param>
    public void RegisterTaskObject(object key, object obj, RegisteredTaskObjectLifetime lifetime, bool allowEarlyCollection)
    {
    }

    /// <summary>
    /// Test double for UnregisterTaskObject.
    /// </summary>
    /// <param name="key">The key argument.</param>
    /// <param name="lifetime">The lifetime argument.</param>
    /// <returns>The result.</returns>
    public object? UnregisterTaskObject(object key, RegisteredTaskObjectLifetime lifetime) => null;

    /// <summary>
    /// Test double for LogsMessagesOfImportance.
    /// </summary>
    /// <param name="importance">The importance argument.</param>
    /// <returns>The result.</returns>
    public bool LogsMessagesOfImportance(MessageImportance importance) => true;

    /// <summary>
    /// Test double for IsTaskInputLoggingEnabled.
    /// </summary>
    /// <returns>The result.</returns>
    public bool IsTaskInputLoggingEnabled => false;

    /// <summary>
    /// Test double for LogTelemetry.
    /// </summary>
    /// <param name="eventName">The eventName argument.</param>
    /// <param name="properties">The properties argument.</param>
    public void LogTelemetry(string eventName, IDictionary<string, string> properties)
    {
    }

    /// <summary>
    /// Test double for GetGlobalProperties.
    /// </summary>
    /// <returns>The result.</returns>
    public IReadOnlyDictionary<string, string> GetGlobalProperties() => new Dictionary<string, string>();

    /// <summary>
    /// Test double for AllowFailureWithoutError.
    /// </summary>
    /// <returns>The result.</returns>
    public bool AllowFailureWithoutError { get; set; }

    /// <summary>
    /// Test double for BuildProjectFile.
    /// </summary>
    /// <param name="projectFileName">The projectFileName argument.</param>
    /// <param name="targetNames">The targetNames argument.</param>
    /// <param name="globalProperties">The globalProperties argument.</param>
    /// <param name="targetOutputs">The targetOutputs argument.</param>
    /// <param name="toolsVersion">The toolsVersion argument.</param>
    /// <returns>The result.</returns>
    public bool BuildProjectFile(string projectFileName, string[] targetNames, System.Collections.IDictionary globalProperties, System.Collections.IDictionary targetOutputs, string toolsVersion) => true;
}
