CC = swiftc
FLAGS = -O

xl2430: xl2430.swift
	$(CC) $(FLAGS) -o xl2430 xl2430.swift

install: xl2430
	mkdir -p ~/bin
	cp xl2430 ~/bin/xl2430

clean:
	rm -f xl2430

.PHONY: install clean
