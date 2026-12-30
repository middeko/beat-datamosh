
# runtimes to build/bundle:
flatpak install --user flathub org.freedesktop.Platform//26.08 org.freedesktop.Sdk//26.08 org.freedesktop.Sdk.Extension.node22//26.08

## then just
rm -rf build-dir repo
flatpak-builder --verbose --keep-build-dirs build-dir flatpak.yml

## bundle to .flatpak file (you share this one)
flatpak build-export repo build-dir
flatpak build-bundle repo datamosh.flatpak org.middeko.Datamosh


# user install (theyll know how)
flatpak install --user datamosh.flatpak

# user run 
flatpak run org.middeko.Datamosh
