window.googleMaps = {
    showAddress: async function (elementId, address) {

        console.log("Adresse reçue :", address);

        if (typeof google === "undefined") {
            console.error("Google Maps n'est pas chargé.");
            return;
        }

        const mapElement = document.getElementById(elementId);

        if (!mapElement) {
            console.error("Élément map introuvable.");
            return;
        }

        const geocoder = new google.maps.Geocoder();

        try {
            const response = await geocoder.geocode({
                address: address
            });

            if (response.results.length === 0) {
                console.error("Adresse introuvable.");
                return;
            }

            const location =
                response.results[0].geometry.location;

            const map = new google.maps.Map(
                mapElement,
                {
                    center: location,
                    zoom: 15,
                    mapId: "DEMO_MAP_ID"
                }
            );

            const { AdvancedMarkerElement } =
                await google.maps.importLibrary("marker");

            new AdvancedMarkerElement({
                map: map,
                position: location,
                title: address
            });
        }
        catch (error) {
            console.error("Erreur Google Maps :", error);
        }
    }
};