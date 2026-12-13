cmake_minimum_required(VERSION 3.26)
project(ZvecNativeBridge CXX C)

# Vendored thirdparty (e.g. googletest 1.10) still declares cmake_minimum_required < 3.5.
# CMake 4+ rejects those unless this policy floor is set (matches local _configure_ninja.bat).
set(CMAKE_POLICY_VERSION_MINIMUM 3.5 CACHE STRING "Allow vendored thirdparty cmake_minimum_required < 3.5" FORCE)

# Require C++17 (matches Alibaba ZVec)
set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

# Consume upstream Alibaba zvec; build its official fat C API DLL (zvec_c_api).
set(OVERRIDE_GIT_DESCRIBE "v0.9.0" CACHE STRING "Force zvec ABI version (shallow clones have no tags)" FORCE)

set(BUILD_TESTING OFF CACHE BOOL "Disable Zvec tests" FORCE)
set(BUILD_TOOLS OFF CACHE BOOL "Disable Zvec tools" FORCE)
set(BUILD_EXAMPLES OFF CACHE BOOL "Disable Zvec examples" FORCE)
set(BUILD_BENCHMARKS OFF CACHE BOOL "Disable Zvec benchmarks" FORCE)
set(BUILD_PYTHON_BINDINGS OFF CACHE BOOL "Disable Zvec Python bindings" FORCE)
set(BUILD_C_BINDINGS ON CACHE BOOL "Build upstream official zvec_c_api" FORCE)

# Snowball codegen uses GNU make + a Unix-style host CC (MinGW gcc on Windows).
if(WIN32 AND NOT SNOWBALL_HOST_CC)
  find_program(_ZVEC_MINGW_GCC NAMES gcc)
  if(_ZVEC_MINGW_GCC)
    set(SNOWBALL_HOST_CC "${_ZVEC_MINGW_GCC}" CACHE STRING "Host C compiler for Snowball codegen" FORCE)
    message(STATUS "SNOWBALL_HOST_CC=${SNOWBALL_HOST_CC}")
  endif()
endif()

add_subdirectory(external/zvec)
