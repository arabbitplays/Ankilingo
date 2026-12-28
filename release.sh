#!/usr/bin/env bash
set -euo pipefail

version_regex='([0-9]+_[0-9]+(_[0-9]+)?)'
release_dir="./releases"
publish_dir="./Ankilingo/bin/Release/net10.0/win-x64/publish"

extract_version() {
    local path="$1"

    if [[ "$path" =~ $version_regex ]]; then
        echo "${BASH_REMATCH[1]}"
    fi
}

start_phase() {
    local phase="$1"
    echo ""
    echo "----------------------------------------------------------------"
    echo "Starting phase: $phase"
    echo "----------------------------------------------------------------"
    echo ""
}

build_release() {
    local version="$1"

    start_phase "Building the project"

    (
        cd Ankilingo || exit 1
        dotnet publish -c Release -r win-x64 --self-contained true \
            -p:UseAppHost=true -p:PublishSingleFile=true
    )

    if [[ ! -d "$publish_dir" ]] || [[ -z "$(ls -A "$publish_dir")" ]]; then
        echo "Publish output missing or empty at $publish_dir — aborting." >&2
        exit 1
    fi

    start_phase "Copy into releases"

    local out_name="Ankilingo-v${version}"
    local target_dir="$release_dir/x64/$out_name"
    mkdir -p "$target_dir"
    cp -rv "$publish_dir/." "$target_dir/"

    start_phase "Zipping target dir"
    (
        cd "$release_dir/x64" || exit 1
        zip -r "$out_name.zip" "$out_name"
    )

    start_phase "Removing target_dir"
    rm -rfv "$target_dir"

    start_phase "Cleaning build output"
    rm -rfv "$publish_dir"
    rm -rfv "./Ankilingo/obj"

    echo "Packed release: $target_dir.zip"
}

release_version() {
    local version="$1"

    build_release "$version"

    echo ""
    echo "----------------------------------------------------------------"
    echo "----------------------------------------------------------------"
    echo ""

    echo "Release of version $version finished"
}

if [[ ! -f "./Ankilingo/Ankilingo.csproj" ]]; then
    echo "Run script from the repository root"
    exit 1
fi

mkdir -p "$release_dir/x64"

echo "Welcome to the Ankilingo release helper :)"

echo "Existing versions: "
existing_versions=()
for f in ./releases/x64/*; do
    if [[ "$f" == *.zip ]]; then
        version=$(extract_version "$f")
        if [[ -n "$version" ]]; then
            existing_versions+=("$version")
            echo "$version"
        fi
    fi
done

echo ""
while true; do
    read -r -p "Enter new version number: " new_version

    if [[ "$new_version" =~ $version_regex ]]; then
        found=0
        for v in "${existing_versions[@]}"; do
            if [[ "$v" == "$new_version" ]]; then
                found=1
                break
            fi
        done

        if [[ "$found" -eq 1 ]]; then
            echo "Version already exists"
            continue
        fi

        release_version "$new_version"
        break
    else
        echo "Invalid format. Use x_y or x_y_z"
    fi
done
