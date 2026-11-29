// Shared driver source: compiled twice, once against upstream LiteDB (UPSTREAM defined)
// and once against PlainBytes.LiteDB. Keep this code restricted to API present in both.
#if UPSTREAM
global using LiteDB;
global using LiteDB.Engine;
#else
global using PlainBytes.LiteDB;
global using PlainBytes.LiteDB.Engine;
#endif
global using System;
global using System.Collections.Generic;
global using System.Globalization;
global using System.IO;
global using System.Linq;
global using System.Text;
global using PlainBytes.LiteDB.Parity;
