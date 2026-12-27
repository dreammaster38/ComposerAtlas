# Copyright (c) 2026 Thomas Guenther
#
# This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this
# file, You can obtain one at https://mozilla.org/MPL/2.0/.
#
# See the "License" section in README.md for details.

cmake_minimum_required(VERSION 3.25)
project(ComposerAtlasPreview LANGUAGES CXX)

set(VST3_SDK_ROOT "" CACHE PATH "Complete Steinberg VST3 SDK checkout")
set(SMTG_USE_STATIC_CRT ON CACHE BOOL "" FORCE)
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")
set(SMTG_ENABLE_VSTGUI_SUPPORT OFF CACHE BOOL "" FORCE)
set(SMTG_ENABLE_VST3_PLUGIN_EXAMPLES OFF CACHE BOOL "" FORCE)
set(SMTG_ENABLE_VST3_HOSTING_EXAMPLES OFF CACHE BOOL "" FORCE)
set(SMTG_ADD_VST3_UTILITIES OFF CACHE BOOL "" FORCE)
add_subdirectory("${VST3_SDK_ROOT}" vst3sdk EXCLUDE_FROM_ALL)
configure_file("${VST3_SDK_ROOT}/LICENSE.txt" "${CMAKE_BINARY_DIR}/VST3-SDK-LICENSE.txt" COPYONLY)

add_executable(ComposerAtlas.Preview
    Preview.cpp
    "${VST3_SDK_ROOT}/public.sdk/source/vst/hosting/module_win32.cpp"
    "${VST3_SDK_ROOT}/public.sdk/source/vst/hosting/plugprovider.cpp"
    "${VST3_SDK_ROOT}/public.sdk/source/common/memorystream.cpp")
target_compile_features(ComposerAtlas.Preview PRIVATE cxx_std_17)
target_compile_options(ComposerAtlas.Preview PRIVATE /utf-8 /W4)
target_compile_definitions(ComposerAtlas.Preview PRIVATE NOMINMAX WIN32_LEAN_AND_MEAN)
target_link_libraries(ComposerAtlas.Preview PRIVATE sdk_hosting sdk_common ole32 shell32 user32 winmm)
