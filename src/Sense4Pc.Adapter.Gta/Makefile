CXX := x86_64-w64-mingw32-g++
PLUGIN := bin/Sense4Pc.Adapter.Gta.asi

$(PLUGIN): GtaScript.cpp StateReporter.h Makefile
	mkdir -p bin
	$(CXX) -std=c++20 -O2 -Wall -Wextra -Werror -shared -static -o $@ GtaScript.cpp -lws2_32
