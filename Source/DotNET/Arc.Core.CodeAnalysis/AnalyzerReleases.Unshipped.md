### New Rules
Rule ID|Category|Severity|Notes
--------|----------|----------|--------------------
ARC0001|Arc|Error|Incorrect Query method signature on ReadModel
ARC0002|Arc|Warning|Missing [Command] attribute on command-like type
ARC0003|Arc|Error|Handle() must be on [Command] type
ARC0004|Arc|Error|[Command] type must have public Handle() method
ARC0005|Arc|Warning|Value produced by Provide is not consumed by Handle
ARC0006|Arc|Warning|Command-scoped read model can be missing
ARC0007|Arc|Warning|Command should be declared as a record
ARC0008|Arc|Warning|ReadModel should be declared as a record
ARC0009|Arc|Warning|Concept should be declared as a record
ARC0010|Arc|Warning|Command Handle() wraps a synchronous result in a Task
ARC0011|Arc|Warning|[Roles] argument should use nameof instead of a string literal
ARC0012|Arc|Warning|Arc artifact throws a built-in exception type
ARC0013|Arc|Warning|Validator rule dereferences a possibly-null concept member
ARC0014|Arc|Error|Generic query method on ReadModel
ARC0015|Arc|Warning|Query parameter converted to a concept in the method body
ARC0016|Arc|Error|Invalid command operation method
ARC0017|Arc|Error|Use CommandOperations for operation batches
ARC0018|Arc|Error|Operation cannot have a generated invoker
ARC0019|Arc|Warning|[AllowAnonymous] conflicts with [Authorize] or [Roles] on the same declaration
ARC0020|Arc|Warning|ASP.NET Core authorization attribute is not enforced without Arc's ASP.NET Core integration
ARC0021|Arc|Warning|Authorization setting is not evaluated on a model-bound Arc artifact
ARC0022|Arc|Error|Invalid generated value parameter type
ARC0023|Arc|Error|Generated value declared outside a command Handle method
ARC0024|Arc|Error|Generated value names must be non-empty and unique
ARC0025|Arc|Warning|Provide supplies a generated value type
ARC0026|Arc|Error|Invalid explicit query declaration
ARC0027|Arc|Warning|Generated value implements both generation contracts
ARC0028|Arc|Info|Move inline generation to a generated parameter
ARC0029|Arc|Warning|Non-public static method is not exposed as a query
ARC0030|Arc|Info|Composite key requires accessor registration
ARC0031|Arc|Info|Command key properties are read through reflection
ARC0033|Arc|Disabled|Specification file is not completely wrapped in a Debug guard (disabled by default)
ARC0034|Arc|Disabled|Command or query does not declare an explicit authorization decision (disabled by default)
ARC0035|Arc|Warning|Service locator used in a slice
ARC0036|Arc|Warning|Handler has too many dependencies
ARC0037|Arc|Warning|HTTP request type used in a slice
