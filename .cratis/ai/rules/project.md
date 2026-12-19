First, read the shared rules at `.cratis/ai/rules/general.md` from the repository root.

# Arc — project context

Cratis Arc: the open-source (MIT) opinionated CQRS application framework for
ASP.NET Core — commands, queries, validation, authorization, and TypeScript
proxy generation. Works without event sourcing, with optional Chronicle
integration. A framework repository, not an application: do not apply
event-sourced application patterns here.

## Project concerns

Read every concern below before working in this repository. Together they are the project-owned instructions and override conflicting shared guidance.

- [What Arc owns](.cratis/ai/rules/project/what-arc-owns.md)
- [Commands](.cratis/ai/rules/project/commands.md)
- [Command handlers never return an optional event](.cratis/ai/rules/project/command-handler-results.md)
- [Generator diagnostics live in the shared descriptor class](.cratis/ai/rules/project/generator-diagnostics.md)
- [AI-assisted development](.cratis/ai/rules/project/ai-assisted-development.md)
