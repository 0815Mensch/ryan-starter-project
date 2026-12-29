# Rule table

One row per SonarAnalyzer 9.32 rule that is on today. Full: the replacement failed every breaking form tried. Partial: only some. None: nothing tried checks the same thing. See spec.md for what was not verified.

331 rules: 81 full, 96 partial, 154 none. 22 of them report nothing with today's settings.

| Rule | Title | Replacement | Cover | Also hits | Note |
|---|---|---|---|---|---|
| S101 | Types should be named in PascalCase | IDE1006, CA1707 | partial | CA1715,CS8981 | Needs naming-style config. Misses acronym casing (XMLHTTPThing) and internal underscore names; CA1707 public only. |
| S103 | Lines should not be too long | RCS0056 | partial |  | Set roslynator_max_line_length = 120. On a code line 120 passes, 121 fails for both. Misses comment lines and lines made long by a trailing comment. |
| S104 | Files should not have too many lines of code | none | none |  | No file-length rule fired; 301 lines fails Sonar, 300 passes. |
| S107 | Methods should not have too many parameters | none | none |  | No parameter-count rule found; tried method, constructor, delegate with 6. |
| S108 | Nested blocks of code should not be left empty | MA0090, CS1522, RCS1075 | partial | RCS1259 | Only empty else, finally, switch, catch(Exception). Misses empty if, for, foreach, while, do, lock. |
| S112 | General or reserved exceptions should never be thrown | CA2201 | full | MA0012,MA0014 | MA0012/MA0014 miss Exception and SystemException. |
| S125 | Sections of code should not be commented out | none | none |  | No commented-out code rule fired. |
| S127 | "for" loop stop conditions should be invariant | none | none |  | Sonar fired on counter updated in loop body; nothing matched. |
| S134 | Control flow statements "if", "switch", "for", "foreach", "while", "do"  and "try" should not be nested too deeply | none | none |  | Nesting 4 fails Sonar, 3 passes; no nesting-depth rule. |
| S818 | Literal suffixes should be upper case | CS0078 | full |  | Both flag only lowercase l; u, f, d, m, ul fired neither. |
| S907 | "goto" statement should not be used | none | none |  | No goto rule fired. |
| S927 | Parameter names should match base declaration and other partial definitions | RCS1168, CS8826 | full | CA1725 | CA1725 misses internal interfaces. CS8826 covers partial methods. |
| S1006 | Method overrides should not change parameter defaults | MA0061 | full |  | Tried base overrides and interface implementation. |
| S1048 | Finalizers should not throw exceptions | MA0086 | full | CA1065 |  |
| S1066 | Mergeable "if" statements should be combined | RCS1061 | full |  | Tried braced, braceless and else-nested forms. |
| S1067 | Expressions should not be too complex | none | none |  | 4 operators fail Sonar, 3 pass. CA1502 measures method complexity, not expressions. |
| S1075 | URIs should not be hardcoded | none | none |  | No hardcoded URI or path rule fired. |
| S1104 | Fields should not have public accessibility | MA0069, CA1051 | full | CA2211 | MA0069 static, CA1051 instance; CA1051 also flags public readonly fields. Static fields: public types only. |
| S1110 | Redundant pairs of parentheses should be removed | IDE0047 | full | RCS1032 |  |
| S1116 | Empty statements should be removed | MA0037 | full | RCS1259 |  |
| S1117 | Local variables should not shadow class fields or properties | MA0084 | full |  | Tried field, property, foreach variable. |
| S1118 | Utility classes should not have public constructors | MA0036, CA1052 | full | RCS1102 | MA0036 misses explicit public constructor; CA1052 misses internal classes. Both needed. |
| S1121 | Assignments should not be made from within sub-expressions | none | none |  | IDE0059, RCS1162 flag different things. |
| S1123 | "Obsolete" attributes should include explanations | MA0070, CA1041 | full |  | MA0070 misses Obsolete(""); CA1041 misses internal members. Both needed. |
| S1125 | Boolean literals should not be redundant | RCS1033, RCS1068, RCS1104 | full | MA0073,IDE0100,IDE0075 | MA0073 covers only == and != forms. |
| S1128 | Unnecessary "using" should be removed | IDE0005 | full |  | Needs GenerateDocumentationFile and code style in build; one report per using block. |
| S1133 | Deprecated code should be removed | none | none |  | CA1041/MA0070 flag only missing messages, not deprecated code. |
| S1134 | Track uses of "FIXME" tags | none | none |  | MA0026 flags TODO only, not FIXME. |
| S1135 | Track uses of "TODO" tags | MA0026 | full |  |  |
| S1144 | Unused private types or members should be removed | IDE0051, MA0182 | partial | RCS1213,CA1823 | MA0182 adds private nested class and delegate. Also flags unused internal types. Misses, at least: unused non-private methods, properties, constants, indexers and constructors, and fields set but never read, in private nested types; unused private set accessors in any type. |
| S1155 | "Any()" should be used to test for emptiness | MA0031 | full | CA1827,RCS1077 |  |
| S1163 | Exceptions should not be thrown in finally blocks | MA0072 | full | CA2219 |  |
| S1168 | Empty arrays and collections should be returned instead of null | none | none |  | Sonar fires only with nullable disabled; no candidate fired. |
| S1172 | Unused method parameters should be removed | IDE0060 | partial | RCS1163 | Misses methods that only throw, the implementing part of a partial method, and parameters named `_` or `_1`. |
| S1185 | Overriding members should do more than simply call the same member in the base class | RCS1132 | full |  | Also flags redundant GetHashCode override, which Sonar ignored. |
| S1186 | Methods should not be empty | none | none |  | No empty-method rule fired. |
| S1199 | Nested code blocks should not be used | none | none |  | RCS1031 flags only switch-section braces, which Sonar ignored. |
| S1206 | "Equals(Object)" and "GetHashCode()" should be overridden in pairs | CS0659 | partial |  | Misses GetHashCode overridden without Equals. |
| S1210 | "Equals" and the comparison operators should be overridden when implementing "IComparable" | MA0097, CS0660 | full | CA1036 | MA0097 misses operators without Equals; CS0660 catches that. CA1036 public only tried. |
| S1215 | "GC.Collect" should not be called | none | none |  | No GC.Collect rule fired. |
| S1244 | Floating point numbers should not be tested for equality | MA0082 | partial | CA2242 | Only NaN comparisons; misses ==, != and <=&&>= on floats. |
| S1264 | A "while" loop should be used instead of a "for" loop | none | none |  |  |
| S1313 | Using hardcoded IP addresses is security-sensitive | none | none |  | Sonar needs rule listed in SonarLint.xml (hotspot). Silent today: needs a SonarLint.xml listing. |
| S1450 | Private fields only used as local variables in methods should become local variables | none | none |  |  |
| S1481 | Unused local variables should be removed | IDE0059, CS0168 | partial | CS0219 | Misses locals named `_` or `_1`, an unused ref local and an unused `Span` from `stackalloc`, also with CS0219. |
| S1607 | Tests should not be ignored | none | none |  | Judged for xUnit, the test framework here. |
| S1643 | Strings should not be concatenated using '+' in a loop | none | none |  | RCS1058/IDE0054 only suggest compound assignment. |
| S1656 | Variables should not be self-assigned | CS1717, CA2245 | partial |  | Misses array element self-assignment (y[0] = y[0]). |
| S1694 | An abstract class should have both abstract and concrete methods | none | none |  |  |
| S1696 | NullReferenceException should not be caught | none | none |  |  |
| S1699 | Constructors should only call non-overridable methods | MA0056 | full | CA2214 |  |
| S1751 | Loops with at most one iteration should be refactored | none | none |  | CS0162 flags only unreachable for-incrementer, different meaning. |
| S1764 | Identical expressions should not be used on both sides of operators | MA0172, CS1718 | partial |  | Logical and comparison only; misses subtraction, division, modulo and bitwise operators. MA0172 off by default. |
| S1848 | Objects should not be created to be dropped immediately without being used | CA1806 | partial |  | `new T()` with `where T : new()` slips through. |
| S1854 | Unused assignments should be removed | IDE0059 | partial |  | Misses `return x++`, dead stores in a lambda of a static field initializer and inside some `try` blocks, a `Span` assigned again with `stackalloc`, and locals named `_`. |
| S1862 | Related "if/else if" statements should not have the same condition | none | none |  | MA0140 is about identical branches, not conditions. |
| S1871 | Two branches in a conditional structure should not have exactly the same implementation | MA0140 | partial | RCS1136 | Only two-way if/else. Misses else-if chains and switch sections. |
| S1905 | Redundant casts should not be used | IDE0004 | partial | RCS1145 | Misses redundant Cast<T>() and OfType<T>() calls. |
| S1939 | Inheritance list should not be redundant | RCS1182, RCS1042 | partial |  | Misses explicit : object and interface already implemented by base class. |
| S1940 | Boolean checks should not be inverted | RCS1068 | full |  | Also flags !!x. |
| S1944 | Invalid casts should be avoided | none | none |  | Sonar fired only on class cast to unimplemented interface. |
| S1994 | "for" loop increment clauses should modify the loops' counters | none | none |  |  |
| S2053 | Password hashing functions should use an unpredictable salt | none | none |  | SYSLIB0060 flags obsolete constructor, not predictable salt. |
| S2068 | Hard-coded credentials are security-sensitive | none | none |  | Sonar needs rule listed in SonarLint.xml. Silent today: needs a SonarLint.xml listing. |
| S2077 | Formatting SQL queries is security-sensitive | CA2100, EF1002, EF1003 | partial |  | EF ids ship with EF Core. Misses string.Format into ExecuteSqlRaw; CA2100 also flags other queries. Silent today: needs a SonarLint.xml listing. |
| S2092 | Creating cookies without the "secure" flag is security-sensitive | none | none |  | CA5382/CA5383 silent on net10 cookies. Sonar needs rule listed in SonarLint.xml. Silent today: needs a SonarLint.xml listing. |
| S2094 | Classes should not be empty | none | none |  | MA0206 is about braces, not empty classes. |
| S2114 | Collections should not be passed as arguments to their own methods | none | none |  |  |
| S2115 | A secure password should be used when connecting to a database | none | none |  |  |
| S2123 | Values should not be uselessly incremented | none | none |  | RCS1212 flags only x = x++ before return, different meaning. |
| S2139 | Exceptions should be either logged or rethrown but not both | none | none |  |  |
| S2166 | Classes named like "Exception" should extend "Exception" or a subclass | CA1711 | partial |  | Wider: other reserved suffixes. Set dotnet_code_quality.api_surface = all, or internal types are missed. `Cexception` and `DEXCEPTION` slip through: CA1711 is case-sensitive. |
| S2178 | Short-circuit logic should be used in boolean contexts | RCS1233 | full |  |  |
| S2183 | Integral numbers should not be shifted by zero or more than their number of bits-1 | none | none |  | Zero and over-width shifts: nothing fired. |
| S2184 | Results of integer division should not be assigned to floating point variables | none | none |  | Integer division into float/double: nothing fired. |
| S2187 | Test classes should contain at least one test case | none | none |  | Judged for xUnit, the test framework here. |
| S2190 | Loops and recursions should not be infinite | CA2011 | partial |  | Only setter assigning itself; misses endless loops, method and getter recursion. |
| S2198 | Unnecessary mathematical comparisons should not be made | none | none | CS0652 | CS0652 covers only out-of-range integer constants, which Sonar did not flag. |
| S2201 | Methods without side effects should not have their return values ignored | CA1806, MA0060 | partial |  | IDE0058 would catch it (not enabled). |
| S2219 | Runtime type checking should be simplified | RCS1172 | partial |  | Only '(o as T) != null'; misses IsInstanceOfType and IsAssignableFrom(o.GetType()). |
| S2222 | Locks should be released on all paths | none | none |  | Monitor.Exit missing on a path: nothing fired. |
| S2223 | Non-constant static fields should not be visible | MA0069 | partial | CA2211 | Misses internal static fields; public and protected covered. Replacement sees public types only. |
| S2225 | "ToString()" method should not return null | CS8603 | partial |  | Needs Nullable enable; misses methods declared 'string?' returning null. |
| S2234 | Arguments should be passed in the same order as the method parameters | none | none |  | Swapped arguments: nothing fired. |
| S2245 | Using pseudorandom number generators (PRNGs) is security-sensitive | CA5394 | partial |  | Flags Random method calls, not construction: 'new Random(1)' alone is missed. Silent today: needs a SonarLint.xml listing. |
| S2251 | A "for" loop update clause should move the counter in the right direction | none | none |  | Wrong loop direction: nothing fired. |
| S2252 | For-loop conditions should be true at least once | none | none |  | Never-true loop condition: nothing fired. |
| S2257 | Using non-standard cryptographic algorithms is security-sensitive | none | none |  | Custom HashAlgorithm/ICryptoTransform: nothing fired. Sonar hotspot needs S2257 in SonarLint.xml. Silent today: needs a SonarLint.xml listing. |
| S2259 | Null pointers should not be dereferenced | CS8602 | partial |  | Needs Nullable enable. `GetType()` on an empty `int?` slips through; only CS8629 reports it. |
| S2275 | Composite format strings should not lead to unexpected behavior at runtime | CA2241 | partial | IDE0043 | IDE0043 only caught the missing-argument form. `string.Format("{0} {1}", new[] { "a" })` slips through. |
| S2290 | Field-like events should not be virtual | CA1070 | full |  | Set dotnet_code_quality.api_surface = all, or internal types are missed. |
| S2291 | Overflow checking should not be disabled for "Enumerable.Sum" | none | none |  | Sum inside unchecked: nothing fired. |
| S2292 | Trivial properties should be auto-implemented | IDE0032 | partial | RCS1085 | Misses a backing field that is not private or is passed by reference, virtual, overriding, explicit interface and static interface properties, and mutable struct fields. |
| S2306 | "async" and "await" should not be used as identifiers | CS8981 | partial |  | Only lowercase type named async; misses locals, parameters, properties, fields. |
| S2326 | Unused type parameters should be removed | RCS1164 | partial |  | Method type parameters only; misses unused class type parameter. |
| S2328 | "GetHashCode" should not reference mutable fields | none | none |  | Mutable field in GetHashCode: nothing fired. |
| S2344 | Enumeration type names should not have "Flags" or "Enum" suffixes | CA1711 | partial |  | Wider: other suffixes. Set dotnet_code_quality.api_surface = all, or internal types are missed. `Denum`, `EENUM` and `Fflags` slip through: CA1711 is case-sensitive. |
| S2345 | Flags enumerations should explicitly initialize all their members | RCS1161 | full |  | Wider: any enum without explicit values, not only Flags. |
| S2346 | Flags enumerations zero-value members should be named "None" | CA1008 | partial |  | Wider: also checks zero member rules. Set dotnet_code_quality.api_surface = all, or internal types are missed. A zero value named `NONE` or `none` slips through. |
| S2365 | Properties should not make collection or array copies | CA1819 | partial |  | Array properties only (wider there); misses ToList copies. api_surface = all for internal. |
| S2368 | Public methods should not have multidimensional array parameters | CA1814 | partial |  | Multidimensional only (anywhere); misses jagged int[][] parameters. |
| S2372 | Exceptions should not be thrown from property getters | CA1065 | partial |  | Misses internal types, even with api_surface = all. Wider on expression-bodied getters. Replacement sees public types only. |
| S2376 | Write-only properties should not be used | CA1044 | partial |  | Set dotnet_code_quality.api_surface = all, or internal types are missed. A write-only property that implements an interface slips through. |
| S2386 | Mutable fields should not be "public static" | MA0069 | partial | CA2211 | Non-readonly static fields only; misses readonly List and Dictionary. Replacement sees public types only. |
| S2437 | Unnecessary bit operations should not be performed | none | none |  | '& -1', '\| 0', '^ 0': nothing fired. |
| S2445 | Blocks should be synchronized on read-only fields | none | none | IDE0044 | IDE0044 catches only never-reassigned lock field, as a general readonly rule. |
| S2479 | Whitespace and control characters in string literals should be explicit | MA0243 | full |  | Wider: also flags non-breaking space. |
| S2486 | Generic exceptions should not be ignored | CA1031 | partial | RCS1075 | Wider: any general catch without rethrow. RCS1075 misses bare catch. An empty `catch` in a lambda in a static field initializer slips through. |
| S2551 | Shared resources should not be used for locking | MA0064 | full | CA2002, RCS1059 | this and typeof covered. CA2002 also flags strings. |
| S2583 | Conditionally executed code should be reachable | CA1508 | partial |  | Catches repeated null check; misses constant local condition. |
| S2589 | Boolean expressions should not be gratuitous | CA1508 | partial |  | Caught only needless '?.'; misses constant local and repeated nested condition. |
| S2612 | Setting loose file permissions is security-sensitive | none | none |  | Everyone FileSystemAccessRule: nothing fired. Sonar hotspot needs S2612 in SonarLint.xml. Silent today: needs a SonarLint.xml listing. |
| S2629 | Logging templates should be constant | CA2254 | partial |  | ILogger only; misses Serilog, which Sonar flags. |
| S2674 | The length returned from a stream read should be checked | MA0060 | full | CA2022 |  |
| S2681 | Multiline blocks should be enclosed in curly braces | IDE0011 | partial | RCS1007 | Misses a preprocessor directive between an `if` and its body. |
| S2688 | "NaN" should not be used in comparisons | MA0082 | full | CA2242, RCS1215 |  |
| S2692 | "IndexOf" checks should not be for positive numbers | none | none |  | IndexOf > 0: nothing fired. |
| S2696 | Instance members should not write to "static" fields | none | none |  | Instance member writing static field: nothing fired. |
| S2699 | Tests should include assertions | none | none |  | Judged for xUnit, the test framework here. |
| S2701 | Literal boolean values should not be used in assertions | xUnit2004 | partial |  | Judged for xUnit, the test framework here. |
| S2737 | "catch" clauses should do more than rethrow | RCS1265 | partial |  | Only bare catch rethrow; misses typed catch that only rethrows. |
| S2743 | Static fields should not be used in generic types | MA0018 | partial | RCS1158 | Misses private static fields. MA0018 is deprecated; CA1000 misses fields. Replacement sees public types only. |
| S2755 | XML parsers should not be vulnerable to XXE attacks | none | none |  | CA3075 silent on net10 for XmlDocument, XmlReaderSettings, XmlTextReader. |
| S2757 | Non-existent operators like "=+" should not be used | none | none | IDE0055 | IDE0055 flags '=+', '=-', '=!' only as formatting. |
| S2761 | Doubled prefix operators "!!" and "~~" should not be used | RCS1068 | partial |  | '!!' only; misses '~~'. |
| S2857 | SQL keywords should be delimited by whitespace | none | none |  | Sonar needs a SQL library using directive; nothing else fired. |
| S2925 | "Thread.Sleep" should not be used in tests | MA0042 | partial | CA1849 | Only async tests; misses Thread.Sleep in void test. Test project. |
| S2930 | "IDisposables" should be disposed | CA2000 | partial |  | Off by default; enable it. An undisposed private field, or a local from `File.Create` or `File.Open`, slips through. |
| S2933 | Fields that are only assigned in the constructor should be "readonly" | IDE0044 | partial | RCS1169 | Misses the fields of a struct that assigns or passes `this`. |
| S2934 | Property assignments should not be made for "readonly" fields not constrained to reference types | none | none |  | Assigning property on readonly generic field: nothing fired. |
| S2953 | Methods named "Dispose" should implement "IDisposable.Dispose" | none | none |  | Dispose without IDisposable: nothing fired. |
| S2955 | Generic parameters not constrained to reference types should not be compared to "null" | RCS1165 | full |  |  |
| S2970 | Assertions should be complete | none | none |  | Judged for xUnit, the test framework here. |
| S2971 | LINQ expressions should be simplified | MA0029 | partial |  | Only Where before Any/Count; misses 'as' plus null filter, Where(is)+Select(as), ToList. |
| S2995 | "Object.ReferenceEquals" should not be used for value types | CA2013 | full |  |  |
| S2996 | "ThreadStatic" fields should not be initialized | CA2019 | full |  |  |
| S2997 | "IDisposables" created in a "using" statement should not be returned | none | none |  | Returning a using-disposed object: nothing fired. |
| S3005 | "ThreadStatic" should not be used on non-static fields | MA0033 | full | CA2259 |  |
| S3010 | Static fields should not be updated in constructors | none | none |  | Static field written in constructor: nothing fired. |
| S3011 | Reflection should not be used to increase accessibility of classes, methods, or fields | none | none |  | NonPublic reflection: nothing fired. |
| S3060 | "is" should not be used with "this" | none | none |  | 'this is T' and switch on this: nothing fired. |
| S3063 | "StringBuilder" data should be used | none | none |  | No candidate fired. |
| S3168 | "async" methods should not return "void" | MA0155 | full |  | MA0155 off by default. Wider: also local, virtual and event handler async void. |
| S3169 | Multiple "OrderBy" calls should not be used | MA0030 | full | RCS1077,MA0159 | Wider: also flags OrderByDescending after OrderBy, IQueryable and static calls. |
| S3172 | Delegates should not be subtracted | none | none |  | No candidate fired. |
| S3217 | "Explicit" conversions of "foreach" loops should not be used | IDE0220 | full |  | Set severity (hidden by default). Also flags object[] to string. |
| S3218 | Inner class members should not shadow outer class "static" or type members | none | none |  | Only naming rule IDE1006 fired on one line, unrelated. |
| S3220 | Method calls should not resolve ambiguously to overloads with "params" | none | none |  | No candidate fired. |
| S3236 | Caller information arguments should not be provided explicitly | MA0108 | partial |  | Only values equal to what compiler fills; misses other explicit values, e.g. line number or path. |
| S3237 | "value" contextual keyword should be used | none | none |  | No candidate fired. |
| S3241 | Methods should not return values that are never used | none | none |  | IDE0058 would catch it (not enabled). |
| S3244 | Anonymous delegates should not be used to unsubscribe from Events | MA0085 | full |  |  |
| S3246 | Generic type parameters should be co/contravariant when possible | none | none |  | No candidate fired. |
| S3247 | Duplicate casts should not be made | RCS1220 | partial | IDE0020 | Misses 'is' followed by 'as'. |
| S3249 | Classes directly extending "object" should not call "base" in "GetHashCode" or "Equals" | none | none | RCS1132 | RCS1132 only flags an override that just calls base, different meaning. |
| S3251 | Implementations should be provided for "partial" methods | none | none |  | No candidate fired. |
| S3256 | "string.IsNullOrEmpty" should be used | CA1820 | partial |  | CA1820 off by default. Wider: also flags == "". `"".Equals(s)` and `string.Empty.Equals(s)` slip through. |
| S3260 | Non-derived "private" classes and records should be "sealed" | MA0053 | full | CA1852 | Wider: also flags internal types. |
| S3261 | Namespaces should not be empty | RCS1259 | full |  |  |
| S3262 | "params" should be used on overrides | MA0081 | full | RCS1193 |  |
| S3263 | Static fields should appear in the order they must be initialized  | MA0195 | full |  |  |
| S3264 | Events should be invoked | CS0067 | partial |  | An event that is only set to null, compared, given a delegate or returned slips through. |
| S3265 | Non-flags enums should not be used in bitwise operations | RCS1130 | full |  |  |
| S3329 | Cipher Block Chaining IVs should be unpredictable | CA5401 | partial |  | CA5401 off by default. Wider: also flags a random IV passed to CreateEncryptor. |
| S3330 | Creating cookies without the "HttpOnly" flag is security-sensitive | CA5396 | partial |  | Only System.Web.HttpCookie (stub tested), not ASP.NET Core CookieOptions. Off by default. Sonar needs SonarLint.xml. Silent today: needs a SonarLint.xml listing. |
| S3343 | Caller information parameters should come at the end of the parameter list | none | none |  | No candidate fired. |
| S3346 | Expressions used in "Debug.Assert" should not produce side effects | none | none |  | No candidate fired. |
| S3358 | Ternary operators should not be nested | RCS1238 | full |  | Set severity (hidden by default). |
| S3363 | Date and time should not be used as a type for primary keys | none | none |  | No candidate fired (EF Core referenced). |
| S3376 | Attribute, EventArgs, and Exception type names should end with the type being extended | MA0057, MA0058, MA0059 | full | CA1710 |  |
| S3397 | "base.Equals" should not be used to check for reference equality in "Equals" if "base" is not "object" | none | none |  | No candidate fired. |
| S3398 | "private" methods called only by inner classes should be moved to those classes | none | none |  | No candidate fired. |
| S3400 | Methods should not return constants | none | none |  | No candidate fired. |
| S3415 | Assertion arguments should be passed in the correct order | xUnit2000 | partial |  | Judged for xUnit, the test framework here. |
| S3427 | Method overloads with default parameter values should not overlap | none | none |  | No candidate fired. |
| S3431 | "[ExpectedException]" should not be used | none | none |  | Judged for xUnit, the test framework here. |
| S3433 | Test method signatures should be correct | xUnit1028, xUnit1048 | partial |  | Judged for xUnit, the test framework here. |
| S3440 | Variables should not be checked against the values they're about to be assigned | none | none | MA0149 | MA0149 only suggests 'is not' for constants, different meaning. |
| S3442 | "abstract" classes should not have "public" constructors | MA0017 | partial | RCS1160,CA1012 | Misses 'protected internal' constructor. |
| S3443 | Type should not be examined on "System.Type" instances | MA0130 | full |  |  |
| S3444 | Interfaces should not simply inherit from base interfaces with colliding members | none | none |  | No candidate fired. |
| S3445 | Exceptions should not be explicitly rethrown | MA0027 | full | CA2200,RCS1044 |  |
| S3447 | "[Optional]" should not be used on "ref" or "out" parameters | none | none |  | No candidate fired. |
| S3449 | Right operands of shift operators should be integers | none | none |  | No candidate fired. |
| S3450 | Parameters with "[DefaultParameterValue]" attributes should also be marked "[Optional]" | MA0087 | full |  |  |
| S3451 | "[DefaultValue]" should not be used when "[DefaultParameterValue]" is meant | MA0088 | full |  | Wider: also flags parameters without [Optional]. |
| S3453 | Classes should not have only "private" constructors | none | none | CA1812 | CA1812 (off by default) only covers never-instantiated internal classes. |
| S3456 | "string.ToCharArray()" and "ReadOnlySpan<T>.ToArray()" should not be called redundantly | RCS1107 | partial |  | Covers string.ToCharArray only; misses ReadOnlySpan<T>.ToArray. |
| S3457 | Composite format strings should be used correctly | MA0183, CA2241 | partial |  | Misses some unused arguments, e.g. "{1} {1}" or "{0} {2}". |
| S3458 | Empty "case" clauses that fall through to the "default" should be omitted | RCS1069 | full |  | Set severity (hidden by default). |
| S3459 | Unassigned members should be removed | CS0649 | partial |  | Fields only; misses unassigned auto-property. |
| S3464 | Type inheritance should not be recursive | none | none |  | No candidate fired. CA5362 crashed the compiler here, disabled. |
| S3466 | Optional parameters should be passed to "base" calls | none | none |  | No candidate fired. |
| S3597 | "ServiceContract" and "OperationContract" attributes should be used together | none | none |  | No candidate fired (System.ServiceModel referenced). |
| S3598 | One-way "OperationContract" methods should have "void" return type | none | none |  | No candidate fired (System.ServiceModel referenced). |
| S3600 | "params" should not be introduced on overrides | RCS1193 | full |  |  |
| S3603 | Methods with "Pure" attribute should return a value  | none | none |  | No candidate fired. |
| S3604 | Member initializer values should not be redundant | none | none |  | No candidate fired. |
| S3610 | Nullable type comparison should not be redundant | none | none |  | No candidate fired. |
| S3626 | Jump statements should not be redundant | RCS1134 | partial |  | Set severity (hidden by default). Misses redundant goto. |
| S3655 | Empty nullable value should not be accessed | CS8629 | partial |  | Needs Nullable enable. Wider: also flags values of unknown state. Under `#nullable disable` an empty value slips through. |
| S3869 | "SafeHandle.DangerousGetHandle" should not be called | none | none |  | No candidate fired. |
| S3871 | Exception types should be "public" | CA1064 | partial |  | CA1064 off by default. A public exception nested in an internal class slips through. |
| S3875 | "operator==" should not be overloaded on reference types | CA1046 | partial |  | CA1046 off by default. Silent when the class also overrides Equals. Replacement sees public types only. |
| S3877 | Exceptions should not be thrown from unexpected methods | CA1065 | partial |  | CA1065 off by default. In internal and private types it reports a throwing Equals or static constructor, but not the same throw in GetHashCode, ToString, Dispose, == or !=. |
| S3878 | Arrays should not be created for params parameters | none | none | MA0005 | MA0005 only flags empty array creation, different meaning. |
| S3881 | "IDisposable" should be implemented correctly | CA1063 | partial |  | CA1063 off by default. `Dispose(true)` without `SuppressFinalize`, and a `Dispose(bool)` override that skips the base, slip through; CA1816 and CA2215 report them. |
| S3885 | "Assembly.Load" should be used | CS0618 | partial |  | Only LoadWithPartialName (obsolete warning); misses LoadFrom and LoadFile. |
| S3887 | Mutable, non-private fields should not be "readonly" | CA1051 | partial |  | Wider: flags any visible instance field. Misses static readonly mutable fields. |
| S3889 | "Thread.Resume" and "Thread.Suspend" should not be used | MA0035 | full | CS0618 | Both Suspend and Resume. CS0618 obsolete warning also fires. |
| S3897 | Classes that provide "Equals(<T>)" should implement "IEquatable<T>" | MA0077 | full |  | Wider: also flags structs. |
| S3903 | Types should be defined in named namespaces | MA0047 | full | CA1050, RCS1110 | Also flags delegates, which Sonar did not. |
| S3904 | Assemblies should have version information | CA1016 | full |  | Project-level; tested with GenerateAssemblyVersionAttribute=false (subfolders ver, verok). |
| S3923 | All branches in a conditional structure should not have exactly the same implementation | MA0140, RCS1136 | partial |  | Misses switch expression. RCS1136 flags any duplicate switch sections (wider). |
| S3925 | "ISerializable" should be implemented correctly | CA2237 | partial |  | Only missing [Serializable]; misses missing/public serialization ctor and non-virtual GetObjectData. Replacement sees public types only. |
| S3926 | Deserialization methods should be provided for "OptionalField" members | none | none |  | Nothing equivalent fired. |
| S3927 | Serialization event handlers should be implemented correctly | none | none |  | Nothing equivalent fired. |
| S3928 | Parameter names used into ArgumentException constructors should match an existing one  | MA0015 | full | CA2208 | All four forms tried. |
| S3949 | Calculations should not overflow | none | none |  | Nothing fired on int add, decrement, multiply overflow. |
| S3963 | "static" fields should be initialized inline | CA1810 | partial |  | Static ctor initialising fields. A static constructor that sets a field of a struct slips through. |
| S3966 | Objects should not be disposed more than once | RCS1133 | partial |  | Only Dispose inside its own using block; misses double Dispose call and using declaration. |
| S3971 | "GC.SuppressFinalize" should not be called | CA1816 | partial |  | this and other-object argument. A call in a constructor slips through. |
| S3972 | Conditionals should start on new lines | IDE0055 | full | RCS0008 | Needs EnforceCodeStyleInBuild; general formatting rule. RCS0008 wider (wants blank line). |
| S3973 | A conditionally executed single line should be denoted by indentation | IDE0055 | full |  | Needs EnforceCodeStyleInBuild; general formatting rule. IDE0011/RCS1007 demand braces, also flag fixed code. |
| S3981 | Collection sizes and array length comparisons should make sense | MA0031, RCS1215 | full |  | MA0031 covers Enumerable.Count(), RCS1215 Count/Length. |
| S3984 | Exceptions should not be created without being thrown | CA1806 | full |  | Bare new exception statements. |
| S3993 | Custom attributes should be marked with "System.AttributeUsageAttribute" | MA0010 | full | CA1018, RCS1203 | Custom attribute without AttributeUsage. |
| S3998 | Threads should not lock on objects with weak identity | CA2002 | full |  | Wider: also string literal and typeof. MA0064 only this/typeof. |
| S4015 | Inherited member visibility should not be decreased | CS0108 | partial |  | Wider: any hiding without new. With new, neither fires. A private method that hides `ToString` or `GetHashCode` slips through. |
| S4019 | Base class methods should not be hidden | CA1061 | partial |  | Misses hiding of a virtual base method with base-typed parameter. |
| S4035 | Classes implementing "IEquatable<T>" should be sealed | MA0053 | full |  | Needs MA0053.public_class_should_be_sealed=true; wider: any uninherited class. |
| S4036 | Searching OS commands in PATH is security-sensitive | none | none |  | Nothing fired; Sonar needs the hotspot listed in SonarLint.xml. Silent today: needs a SonarLint.xml listing. |
| S4050 | Operators should be overloaded consistently | CS0660, CS0661 | partial |  | Only ==/!= without Equals/GetHashCode; misses arithmetic operators without ==. |
| S4052 | Types should not extend outdated base types | CA1058 | full | MA0013 | All eight base types tried. MA0013 only ApplicationException. |
| S4061 | "params" should be used instead of "varargs" | none | none |  | Nothing equivalent fired. |
| S4070 | Non-flags enums should not be marked with "FlagsAttribute" | MA0062 | full | CA2217 | Both flags enums tried. |
| S4136 | Method overloads should be grouped together | none | none |  | Nothing equivalent fired. |
| S4143 | Collection elements should not be replaced unconditionally | none | none |  | CA2244 fires only on initializers, which Sonar did not flag. |
| S4144 | Methods should not have identical implementations | none | none |  | Nothing equivalent fired. |
| S4158 | Empty collections should not be accessed or iterated | none | none |  | CA1825/MA0005 concern zero-length array allocation only. |
| S4159 | Classes should implement their "ExportAttribute" interfaces | none | none |  | Needs System.ComponentModel.Composition. |
| S4200 | Native methods should be wrapped | CA1401 | partial |  | Only public P/Invoke; misses private extern with trivial wrapper. Replacement sees public types only. |
| S4201 | Null checks should not be combined with "is" operator checks | IDE0078 | partial |  | Misses the pair inside a longer condition, such as `x != null && x is string && y`. |
| S4210 | Windows Forms entry points should be marked with STAThread | none | none |  | WinForms exe project (win subfolder). |
| S4211 | Members should not have conflicting transparency annotations | none | none |  | Nothing equivalent fired. |
| S4220 | Events should have proper arguments | MA0091, MA0092, MA0093 | full |  | Instance sender, static sender, null args. |
| S4260 | "ConstructorArgument" parameters should exist in constructors | MA0083 | full |  | WPF project (win subfolder). |
| S4275 | Getters and setters should access the expected fields | none | none |  | Nothing equivalent fired. |
| S4277 | "Shared" parts should not be created with "new" | none | none |  | MEF project. |
| S4347 | Secure random number generators should not output predictable values | none | none |  | BouncyCastle seeding forms tried. |
| S4423 | Weak SSL/TLS protocols should not be used | CA5364, CA5397 | full |  | Enable both; CA5364 ServicePointManager, CA5397 SslProtocols. |
| S4426 | Cryptographic keys should be robust | CA5385, CA5384 | partial |  | Misses default RSACryptoServiceProvider(), RSA.Create(1024), weak EC curve. CA5384 flags any DSA. |
| S4428 | "PartCreationPolicyAttribute" should be used with "ExportAttribute" | none | none |  | MEF project. |
| S4433 | LDAP connections should be authenticated | none | none |  | Nothing equivalent fired. |
| S4456 | Parameter validation in yielding methods should be wrapped | MA0050 | full | RCS1227 | Iterator and async iterator. |
| S4487 | Unread "private" fields should be removed | IDE0052 | partial | CS0414 | Instance, static, increment. Misses an internal or public field that is set but never read in a private nested class. |
| S4502 | Disabling CSRF protections is security-sensitive | CA5391 | partial |  | Misses class-level [IgnoreAntiforgeryToken]; wider: any POST without antiforgery validation. Silent today: needs a SonarLint.xml listing. |
| S4507 | Delivering code in production with debug features activated is security-sensitive | none | none |  | UseDeveloperExceptionPage tried. Silent today: needs a SonarLint.xml listing. |
| S4524 | "default" clauses should be first or last | none | none |  | Nothing equivalent fired. |
| S4545 | "DebuggerDisplayAttribute" strings should reference existing members | MA0151 | partial |  | Misses attribute placed on a property; class-level works. |
| S4581 | "new Guid()" should not be used | MA0067 | full |  | new Guid() and new(). |
| S4583 | Calls to delegate's method "BeginInvoke" should be paired with calls to "EndInvoke" | none | none |  | Nothing equivalent fired. |
| S4586 | Non-async "Task/Task<T>" methods should not return null | RCS1210 | full | MA0022 | MA0022 misses property getter returning null. |
| S4635 | Start index should be used instead of calling Substring | none | none |  | CA1846 silent; IDE0057 means range operator. |
| S4663 | Comments should not be empty | RCS1139 | partial |  | Only empty /// comment; misses //, /* */, /**/. |
| S4790 | Using weak hashing algorithms is security-sensitive | CA5350, CA5351 | full |  | Wider: also flags MD5/SHA1 HashData. Silent today: needs a SonarLint.xml listing. |
| S4792 | Configuring loggers is security-sensitive | none | none |  | Rule is outside SonarWay. Silent today: needs a SonarLint.xml listing. |
| S4830 | Server certificates should be verified during SSL/TLS connections | MA0039, CA5359 | full |  | MA0039 wider: flags any custom validator, even correct ones. |
| S5034 | "ValueTask" should be consumed correctly | CA2012 | partial |  | Double await; also flags .Result and GetResult. A second `await` of a `ValueTask` parameter or field slips through. |
| S5042 | Expanding archive files without controlling resource consumption is security-sensitive | none | none |  | CA5389 is about archive path traversal, one form only; not resource limits. Silent today: needs a SonarLint.xml listing. |
| S5122 | Having a permissive Cross-Origin Resource Sharing policy is security-sensitive | none | none |  | CORS header, AllowAnyOrigin, WithOrigins("*") tried. Silent today: needs a SonarLint.xml listing. |
| S5332 | Using clear-text protocols is security-sensitive | none | none |  | http, ftp, telnet, SmtpClient tried. Silent today: needs a SonarLint.xml listing. |
| S5344 | Passwords should not be stored in plaintext or with a fast hashing algorithm | CA5379, CA5387 | partial | SYSLIB0060 | Only Rfc2898DeriveBytes instances; misses static Pbkdf2, KeyDerivation, Identity PasswordHasherOptions. |
| S5443 | Using publicly writable directories is security-sensitive | none | none |  | Nothing equivalent fired. Silent today: needs a SonarLint.xml listing. |
| S5445 | Insecure temporary file creation methods should not be used | none | none |  | Path.GetTempFileName tried. |
| S5542 | Encryption algorithms should be used with secure mode and padding scheme | CA5358 | partial |  | flags only CipherMode settings: misses AesManaged CBC padding and RSA PKCS1; also flags Aes.Mode=ECB |
| S5547 | Cipher algorithms should be robust | CA5350, CA5351 | partial |  | DES, TripleDES, RC2 flagged. `CryptoConfig.CreateFromName("DES")` and `SymmetricAlgorithm.Create("DES")` slip through. |
| S5659 | JWT should be signed and verified with strong cipher algorithms | none | none |  | JWT.NET verify:false not flagged by any candidate |
| S5693 | Allowing requests with excessive content length is security-sensitive | none | none |  | hotspot; needs rule listed in SonarLint.xml Silent today: needs a SonarLint.xml listing. |
| S5753 | Disabling ASP.NET "Request Validation" feature is security-sensitive | CA5363 | partial |  | misses class-level ValidateInput(false); hotspot needs SonarLint.xml; tested with stub attribute Silent today: needs a SonarLint.xml listing. |
| S5766 | Deserializing objects without performing data validation is security-sensitive | none | none |  | hotspot; needs rule listed in SonarLint.xml Silent today: needs a SonarLint.xml listing. |
| S5773 | Types allowed to be deserialized should be restricted | CA2300 | full | CA2301 | only BinaryFormatter tried (also with unsafe binder); SYSLIB0011 had to be silenced |
| S5856 | Regular expressions should be syntactically valid | none | none |  | SYSLIB1042 errors only on invalid [GeneratedRegex], a form Sonar was not seen to flag |
| S6377 | XML signatures should be validated securely | none | none |  |  |
| S6419 | Azure Functions should be stateless | none | none |  |  |
| S6420 | Client instances should not be recreated on each Azure Function invocation | none | none |  |  |
| S6422 | Calls to "async" methods should not be blocking in Azure Functions | MA0042 | partial | CA1849 | only inside async methods; misses blocking in void or int functions; MA0045 never fired |
| S6424 | Interfaces for durable entities should satisfy the restrictions | none | none |  |  |
| S6444 | Not specifying a timeout for regular expressions is security-sensitive | MA0009 | partial |  | only backtracking-prone patterns; misses simple ones like a+; hotspot needs SonarLint.xml Silent today: needs a SonarLint.xml listing. |
| S6561 | Avoid using "DateTime.Now" for benchmarking or timing operations | none | none |  |  |
| S6562 | Always set the "DateTimeKind" when creating new "DateTime" instances | none | none |  |  |
| S6575 | Use "TimeZoneInfo.FindSystemTimeZoneById" without converting the timezones with "TimezoneConverter" | none | none |  |  |
| S6580 | Use a format provider when parsing date and time | MA0011, CA1305 | partial |  | together miss ParseExact with null provider; MA0011 misses TimeSpan.Parse; CA1305 misses TryParse; both wider |
| S6588 | Use the "UnixEpoch" field instead of creating "DateTime" instances that point to the beginning of the Unix epoch | MA0113, MA0114 | partial |  | miss new DateTime(1970,1,1) without DateTimeKind |
| S6602 | "Find" method should be used instead of the "FirstOrDefault" extension | none | none |  | MA0020 and RCS1077 silent on FirstOrDefault |
| S6603 | The collection-specific "TrueForAll" method should be used instead of the "All" extension | MA0020 | partial |  | List only; misses arrays and ImmutableList |
| S6605 | Collection-specific "Exists" method should be used instead of the "Any" extension | MA0020 | partial |  | List only; misses arrays and ImmutableList |
| S6607 | The collection should be filtered before sorting by using "Where" before "OrderBy" | MA0063 | full | RCS1077 |  |
| S6608 | Prefer indexing instead of "Enumerable" methods on types implementing "IList" | MA0098 | full | RCS1246 |  |
| S6609 | "Min/Max" properties of "Set" types should be used instead of the "Enumerable" extension methods | none | none |  |  |
| S6610 | "StartsWith" and "EndsWith" overloads that take a "char" should be used instead of the ones that take a "string" | CA1866 | full | MA0089 | MA0089 only covers calls that pass StringComparison. CA1865 is left out: 9.32 reports no call that passes a StringComparison. |
| S6612 | The lambda parameter should be used instead of capturing arguments in "ConcurrentDictionary" methods | MA0105 | full |  | wider: any closure where a lambda parameter would do |
| S6613 | "First" and "Last" properties of "LinkedList" should be used instead of the "First()" and "Last()" extension methods | none | none |  |  |
| S6617 | "Contains" should be used instead of "Any" for simple equality checks | none | none |  | MA0020 suggests Exists, not Contains |
| S6618 | "string.Create" should be used instead of "FormattableString" | MA0111 | full |  |  |
| S6640 | Using unsafe code blocks is security-sensitive | CS0227 | full |  | set AllowUnsafeBlocks=false (compile error); hotspot needs SonarLint.xml Silent today: needs a SonarLint.xml listing. |
| S6667 | Logging in a catch clause should pass the caught exception as a parameter. | none | none |  |  |
| S6668 | Logging arguments should be passed to the correct parameter | none | none |  |  |
| S6670 | "Trace.Write" and "Trace.WriteLine" should not be used | none | none |  |  |
| S6672 | Generic logger injection should match enclosing type | MA0180 | full |  |  |
| S6673 | Log message template placeholders should be in the right order | none | none |  |  |
| S6674 | Log message template should be syntactically correct | CA2023 | partial |  | only unclosed brace; misses {}, {A B}, {A,x}, {A:} |
| S6675 | "Trace.WriteLineIf" should not be used with "TraceSwitch" levels | none | none |  |  |
| S6677 | Message template placeholders should be unique | none | none |  |  |
| S6678 | Use PascalCase for named placeholders | CA1727 | partial |  | `{@user}` slips through. |
| S6781 | JWT secret keys should not be disclosed | none | none |  | CA5390 silent on hard-coded JWT key |
| S6797 | Blazor query parameter type should be supported | none | none |  |  |
| S6798 | [JSInvokable] attribute should only be used on public methods | MA0118 | full |  |  |
| S6800 | Component parameter type should match the route parameter type constraint | none | none |  |  |
| S6930 | Backslash should be avoided in route templates | none | none |  |  |
| S6931 | ASP.NET controller actions should not have a route template starting with "/" | none | none |  |  |
| S6932 | Use model binding instead of reading raw request data | none | none |  |  |
| S6934 | A Route attribute should be added to the controller when a route template is specified at the action level | none | none |  |  |
| S6960 | Controllers should not have mixed responsibilities | none | none |  |  |
| S6961 | API Controllers should derive from ControllerBase instead of Controller | none | none |  |  |
| S6962 | You should pool HTTP connections with HttpClientFactory | none | none |  |  |
| S6964 | Value type property used as input in a controller action should be nullable, required or annotated with the JsonRequiredAttribute to avoid under-posting. | none | none |  |  |
| S6965 | REST API actions should be annotated with an HTTP verb attribute | none | none |  | CA5395 fires only on MVC Controller without class route, never where Sonar fired |
| S6966 | Awaitable method should be used | MA0042 | full | CA1849 |  |
| S6967 | ModelState.IsValid should be called in controller actions | none | none |  |  |
| S6968 | Actions that return a value should be annotated with ProducesResponseTypeAttribute containing the return type | none | none |  | Sonar fired only with Swashbuckle referenced |
