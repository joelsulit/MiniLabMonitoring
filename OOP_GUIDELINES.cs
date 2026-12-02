// =====================================================================================================
//  OOP FINAL TERM PROJECT: GUIDELINES COPIED FROM THE INSTRUCTOR'S BRIEF, AND WHERE EACH ONE IS IN THIS CODE
//  (This file contains only comments. It exists so the guidelines travel with the source code.)
// =====================================================================================================
//
//  From the brief, section 04, "Apply object-oriented programming":
//
//    "Use at least three meaningful C# classes beyond the automatically generated Form classes.
//     Your design should visibly demonstrate:
//       - Encapsulation: private fields and/or controlled properties to protect object data.
//       - Constructors and methods: initialize objects and separate business rules from button click handlers.
//       - Inheritance or polymorphism: use a logical base/derived class, interface, or overridden method
//         where it makes sense; be ready to explain it.
//       - Organized structure: avoid placing all computations, SQL queries, and business logic in one
//         button event."
//
//  From the brief, section 03 (features and database):
//    "Every visible active button or menu should perform its intended action. Remove unfinished buttons
//     or features before presentation."
//    "Previously saved records must still appear after the program is closed and opened again."
//
//  From the brief, section 01: Technology = "C# application logic only".
//
//  The brief's own diagram:   USER INTERFACE  ->  C# OOP CLASSES  ->  DATABASE
//  In this project:           Views/          ->  Models/ + Services/ ->  Repositories/ + PostgreSQL
//
// -----------------------------------------------------------------------------------------------------
//  HOW TO FIND THE OOP IN THE CODE: search the whole solution (Ctrl+Shift+F) for these tags
// -----------------------------------------------------------------------------------------------------
//    [OOP: Encapsulation]  private fields, validating properties, private setters
//    [OOP: Constructor]    constructors that initialize objects (one for "new", one for "loaded from database")
//    [OOP: Methods]        business rules written as methods of the object that owns the data
//    [OOP: Inheritance]    a derived class reusing and extending a base class
//    [OOP: Polymorphism]   the same call behaving differently depending on the real object type
//    [OOP: Abstraction]    an abstract class or a simple method hiding complicated details
//    [OOP: Structure]      organized layers: where code is allowed to live, and where it is NOT
//
//  The file Docs/OOP_MAP.md lists every tag with its file and line number, ready for the defense.
//
// -----------------------------------------------------------------------------------------------------
//  THE FIVE BEST PLACES TO EXPLAIN IN THE DEFENSE
// -----------------------------------------------------------------------------------------------------
//    1. Models/User.cs + Admin/VitsOfficer/TechnicalOfficer/Viewer.cs  -> inheritance, polymorphism, abstraction
//    2. Models/TechnicalReport.cs                                    -> encapsulation, constructors, methods
//    3. Models/MaintenanceRecord.cs                                  -> encapsulation, constructors, methods
//    4. Models/LaboratorySchedule.cs (OverlapsWith)                  -> a business rule written in C#
//    5. Any *_Click handler in Views/                                -> structure: thin handler -> service
//
