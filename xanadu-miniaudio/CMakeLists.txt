cmake_minimum_required(VERSION 3.20)

project(xanadu_miniaudio C)

# MSVC: static C runtime, so the DLL does not need the VC++ Redistributable (VCRUNTIME140.dll) on the user's machine.
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

# Shared library "xanadu-miniaudio": miniaudio from ../externals/miniaudio plus the layout catalog
# (xanadu-miniaudio.dll, libxanadu-miniaudio.so, libxanadu-miniaudio.dylib; on iOS xanadu-miniaudio.framework).
add_library(xanadu-miniaudio SHARED src/xanadu_miniaudio.c)

set_target_properties(xanadu-miniaudio PROPERTIES
    C_STANDARD 11
    C_STANDARD_REQUIRED ON
    C_VISIBILITY_PRESET hidden)

target_include_directories(xanadu-miniaudio PRIVATE
    ${CMAKE_CURRENT_SOURCE_DIR}
    ${CMAKE_CURRENT_SOURCE_DIR}/../externals/miniaudio)

# MA_DLL: MA_API exports each function (dllexport / default visibility).
target_compile_definitions(xanadu-miniaudio PRIVATE MA_DLL)

if(MSVC)
    target_compile_options(xanadu-miniaudio PRIVATE /W3 /utf-8)
else()
    target_compile_options(xanadu-miniaudio PRIVATE -Wall)

    # miniaudio loads audio backends with dlopen; it needs pthread and libm.
    find_package(Threads REQUIRED)
    target_link_libraries(xanadu-miniaudio PRIVATE Threads::Threads m ${CMAKE_DL_LIBS})
endif()

if(CMAKE_SYSTEM_NAME STREQUAL "iOS")
    # miniaudio uses AVAudioSession on iOS, so the implementation must be compiled as Objective-C.
    enable_language(OBJC)
    set_source_files_properties(src/xanadu_miniaudio.c PROPERTIES LANGUAGE OBJC)
    set_target_properties(xanadu-miniaudio PROPERTIES
        OBJC_STANDARD 11
        OBJC_VISIBILITY_PRESET hidden)

    # On iOS miniaudio links the frameworks directly instead of loading them at runtime.
    target_link_libraries(xanadu-miniaudio PRIVATE
        "-framework Foundation" "-framework AVFoundation" "-framework AudioToolbox"
        "-framework CoreAudio" "-framework CoreFoundation")

    # A framework bundle: apps embed it (a loose dylib is not allowed); the app build signs it.
    file(STRINGS ${CMAKE_CURRENT_SOURCE_DIR}/../externals/miniaudio/miniaudio.h version_defines
         REGEX "#define MA_VERSION_(MAJOR|MINOR|REVISION) +[0-9]+")

    foreach(part MAJOR MINOR REVISION)
        string(REGEX MATCH "MA_VERSION_${part} +([0-9]+)" _ "${version_defines}")
        set(MA_VERSION_${part} ${CMAKE_MATCH_1})
    endforeach()

    set(XMA_FRAMEWORK_VERSION "${MA_VERSION_MAJOR}.${MA_VERSION_MINOR}.${MA_VERSION_REVISION}")
    set(XMA_FRAMEWORK_IDENTIFIER "com.xanadu.miniaudio")
    set(XMA_MINIMUM_OS_VERSION "${CMAKE_OSX_DEPLOYMENT_TARGET}")

    if(CMAKE_OSX_SYSROOT MATCHES "simulator")
        set(XMA_SUPPORTED_PLATFORM "iPhoneSimulator")
    else()
        set(XMA_SUPPORTED_PLATFORM "iPhoneOS")
    endif()

    # CMake's default Info.plist lacks MinimumOSVersion, which App Store validation requires for embedded frameworks.
    configure_file(cmake/Framework-Info.plist.in ${CMAKE_CURRENT_BINARY_DIR}/Framework-Info.plist @ONLY)

    set_target_properties(xanadu-miniaudio PROPERTIES
        FRAMEWORK TRUE
        MACOSX_FRAMEWORK_IDENTIFIER ${XMA_FRAMEWORK_IDENTIFIER}
        MACOSX_FRAMEWORK_INFO_PLIST ${CMAKE_CURRENT_BINARY_DIR}/Framework-Info.plist
        # The app finds the embedded framework through its rpath: @rpath/xanadu-miniaudio.framework/xanadu-miniaudio.
        INSTALL_NAME_DIR "@rpath"
        BUILD_WITH_INSTALL_NAME_DIR ON)
elseif(APPLE)
    # CoreAudio is linked at runtime unless MA_NO_RUNTIME_LINKING is set; these keep the dylib self-contained.
    target_link_libraries(xanadu-miniaudio PRIVATE "-framework CoreFoundation" "-framework CoreAudio" "-framework AudioToolbox")
endif()

install(TARGETS xanadu-miniaudio RUNTIME DESTINATION . LIBRARY DESTINATION . FRAMEWORK DESTINATION .)
