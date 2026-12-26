@echo off
rem For computers on which the program does not start or closes at once: it draws with OpenGL instead of Vulkan.
start "" "%~dp0christmas-tree-designer.exe" --rendering-method gl_compatibility %*
