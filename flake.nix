
{
  description = "A Nix-flake-based development environment";

  inputs = {
    nixpkgs.url = "github:nixos/nixpkgs/nixos-unstable";
  };

  outputs = { self , nixpkgs ,... }: let
    # system should match the system you are running on
    system = "x86_64-linux";
  in {
    devShells."${system}".default = let
      pkgs = import nixpkgs {
        inherit system;
      };
    in pkgs.mkShell {
      packages = with pkgs; [
      fontconfig
      freetype
      libGL
      libx11
      libxext
      libxrender
      libxi
      libxrandr
      libice
      libsm 
        dotnet-sdk_10
      ];

      buildInputs = with pkgs; [
      ];

      shellHook = ''
        echo "Entered dev env"
        export LD_LIBRARY_PATH=$LD_LIBRARY_PATH:${pkgs.lib.makeLibraryPath [
            pkgs.fontconfig
            pkgs.freetype
            pkgs.libGL
            pkgs.libx11
            pkgs.libxext
            pkgs.libxrender
            pkgs.libxi
            pkgs.libxrandr
            pkgs.libice
            pkgs.libsm
          ]}
      '';
    };
  };
}
