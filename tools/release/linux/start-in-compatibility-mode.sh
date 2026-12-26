#!/bin/sh
# For computers on which the program does not start or closes at once: it draws with OpenGL instead of Vulkan.
exec "$(dirname "$(readlink -f "$0")")/christmas-tree-designer" --rendering-method gl_compatibility "$@"
