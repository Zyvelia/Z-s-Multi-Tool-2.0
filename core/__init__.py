"""Core package bootstrap.

Import sqlite3 explicitly so frozen/PyInstaller Developer Builds bundle the
stdlib sqlite3 package and native _sqlite3 extension for modules that use
SQLite at runtime.
"""

import sqlite3 as _sqlite3_bootstrap

del _sqlite3_bootstrap
