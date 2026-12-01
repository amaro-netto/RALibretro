# -----------------------------------------------------------------------------
# @project Validador RA (Validador de ROMs para RetroAchievements)
# @module Build da biblioteca nativa rahash (rcheevos + CHD) para o app .NET
# @author amaro-netto / Amaro Amarante da Silva Netto
# @company CTRL+3 · ctrl3.com.br (desenvolvedor da empresa)
# @contact contato@amaronetto.com.br
# @date 01/12/2026
# Distribuído sob a GNU GPL v3 (ver COPYING na raiz do repositório).
# Ficam resguardados os direitos morais do autor original, sendo vedada a
# remoção deste aviso de autoria do código-fonte (Lei 9.609/1998).
# -----------------------------------------------------------------------------
#
# Uso (a partir desta pasta):
#   make                                   -> biblioteca para o sistema atual
#   make TARGET=win64                      -> rahash.dll (MinGW x86_64, cross ou MSYS2)
#   make TARGET=win64 CROSS=x86_64-w64-mingw32-
#
# Requer os submódulos src/rcheevos e src/libchdr:
#   git submodule update --init src/rcheevos src/libchdr

ROOT    := ../..
SRC     := $(ROOT)/src
BUILD   ?= build
TARGET  ?= native
CROSS   ?=

ifeq ($(TARGET),win64)
  ifeq ($(CROSS),)
    ifneq ($(OS),Windows_NT)
      CROSS := x86_64-w64-mingw32-
    endif
  endif
  OUT      := $(BUILD)/win64/rahash.dll
  OBJDIR   := $(BUILD)/win64/obj
  LDFLAGS  := -shared -static -static-libgcc -static-libstdc++ -Wl,--out-implib,$(BUILD)/win64/librahash.a
  PLATFLAGS := -m64 -D_WIN32_WINNT=0x0601
else
  OUT      := $(BUILD)/native/librahash.so
  OBJDIR   := $(BUILD)/native/obj
  LDFLAGS  := -shared
  PLATFLAGS := -fPIC -fvisibility=hidden
endif

CC  := $(CROSS)gcc
CXX := $(CROSS)g++

CHD_DIR := $(SRC)/libchdr
INCLUDES := -I$(SRC) -I$(SRC)/rcheevos/include -I$(CHD_DIR)/deps/miniz-3.1.2 \
            -I$(CHD_DIR)/include -I$(CHD_DIR)/deps/lzma-26.02/include -I$(CHD_DIR)/deps/zstd-1.5.7/lib
DEFINES  := -D_CONSOLE -DHAVE_CHD -DZ7_ST -DZSTD_DISABLE_ASM -DNDEBUG
CFLAGS   := -O2 -Wall $(PLATFLAGS) $(DEFINES) $(INCLUDES)
CXXFLAGS := $(CFLAGS) -std=c++11

C_SRCS := \
	$(CHD_DIR)/deps/miniz-3.1.2/miniz.c \
	$(SRC)/rcheevos/src/hash/aes.c \
	$(SRC)/rcheevos/src/hash/rc_cdreader.c \
	$(SRC)/rcheevos/src/hash/rc_hash.c \
	$(SRC)/rcheevos/src/hash/rc_hash_disc.c \
	$(SRC)/rcheevos/src/hash/rc_hash_encrypted.c \
	$(SRC)/rcheevos/src/hash/rc_hash_rom.c \
	$(SRC)/rcheevos/src/hash/rc_hash_zip.c \
	$(SRC)/rcheevos/src/util/md5.c \
	$(CHD_DIR)/deps/lzma-26.02/src/LzmaDec.c \
	$(CHD_DIR)/deps/zstd-1.5.7/zstddeclib.c \
	$(CHD_DIR)/src/libchdr_bitstream.c \
	$(CHD_DIR)/src/libchdr_cdrom.c \
	$(CHD_DIR)/src/libchdr_chd.c \
	$(CHD_DIR)/src/libchdr_codec_avhuff.c \
	$(CHD_DIR)/src/libchdr_codec_cdfl.c \
	$(CHD_DIR)/src/libchdr_codec_cdlz.c \
	$(CHD_DIR)/src/libchdr_codec_cdzl.c \
	$(CHD_DIR)/src/libchdr_codec_cdzs.c \
	$(CHD_DIR)/src/libchdr_codec_flac.c \
	$(CHD_DIR)/src/libchdr_codec_huff.c \
	$(CHD_DIR)/src/libchdr_codec_lzma.c \
	$(CHD_DIR)/src/libchdr_codec_zlib.c \
	$(CHD_DIR)/src/libchdr_codec_zstd.c \
	$(CHD_DIR)/src/libchdr_flac.c \
	$(CHD_DIR)/src/libchdr_huffman.c

CXX_SRCS := \
	$(SRC)/components/Logger.cpp \
	$(SRC)/Util.cpp \
	$(SRC)/HashCHD.cpp \
	rahash_api.cpp

# objetos ficam em $(OBJDIR), espelhando o caminho (../.. vira _/_)
obj_of = $(OBJDIR)/$(subst ../,_/,$(basename $(1))).o
OBJS := $(foreach s,$(C_SRCS) $(CXX_SRCS),$(call obj_of,$(s)))

all: $(OUT)

define C_RULE
$(call obj_of,$(1)): $(1)
	@mkdir -p $$(dir $$@)
	$$(CC) $$(CFLAGS) -c $$< -o $$@
endef
define CXX_RULE
$(call obj_of,$(1)): $(1) rahash_api.h
	@mkdir -p $$(dir $$@)
	$$(CXX) $$(CXXFLAGS) -c $$< -o $$@
endef
$(foreach s,$(C_SRCS),$(eval $(call C_RULE,$(s))))
$(foreach s,$(CXX_SRCS),$(eval $(call CXX_RULE,$(s))))

$(OUT): $(OBJS)
	@mkdir -p $(dir $@)
	$(CXX) -o $@ $(OBJS) $(LDFLAGS)

clean:
	rm -rf $(BUILD)

.PHONY: all clean
